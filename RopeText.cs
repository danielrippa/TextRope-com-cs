using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Text {

    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.AutoDispatch)]
    [Guid("F8A2C56D-3E91-4B74-9D73-C78A5D763A16")]
    [ProgId("Text.Rope")]
    public class RopeText {

        private class LineNode {
            public string[] Lines { get; set; }
            public int LineCount { get; set; }
            public int TotalLength { get; set; }
            public LineNode Left { get; set; }
            public LineNode Right { get; set; }
            
            public LineNode(string[] lines) {
                Lines = lines;
                LineCount = lines.Length;
                Left = null;
                Right = null;
                
                TotalLength = 0;
                foreach (string line in lines) {
                    TotalLength += line.Length + 1;
                }
                if (lines.Length > 0)
                    TotalLength -= 1;
            }
            
            public LineNode(LineNode left, LineNode right) {
                Lines = null;
                Left = left;
                Right = right;
                LineCount = (left?.LineCount ?? 0) + (right?.LineCount ?? 0);
                TotalLength = (left?.TotalLength ?? 0) + (right?.TotalLength ?? 0);
            }
        }

        private LineNode root;
        private int totalLines;
        private int totalLength;
        private const int MAX_LINES_PER_NODE = 64;

        public RopeText() {
            root = new LineNode(new string[] { "" });
            totalLines = 1;
            totalLength = 0;
        }

        public int Height => totalLines;

        public int Width => CalculateWidth();

        public object Stats => GetStats();

        public bool InsertAtLine(int line, int column, string text) {
            if (line < 0 || line >= totalLines || column < 0 || string.IsNullOrEmpty(text))
                return false;

            string[] newLines = text.Split('\n');
            
            string currentLine = GetLine(line);
            if (column > currentLine.Length)
                column = currentLine.Length;

            if (newLines.Length == 1) {
                string modifiedLine = currentLine.Substring(0, column) + text + currentLine.Substring(column);
                return ReplaceLine(line, modifiedLine);
            } else {
                string[] linesToInsert = new string[newLines.Length];
                
                linesToInsert[0] = currentLine.Substring(0, column) + newLines[0];
                
                for (int i = 1; i < newLines.Length - 1; i++) {
                    linesToInsert[i] = newLines[i];
                }
                
                linesToInsert[newLines.Length - 1] = newLines[newLines.Length - 1] + currentLine.Substring(column);
                
                return ReplaceLines(line, 1, linesToInsert);
            }
        }

        public bool DeleteLines(int startLine, int endLine) {
            if (startLine < 0 || endLine > totalLines || startLine >= endLine)
                return false;

            return ReplaceLines(startLine, endLine - startLine, new string[0]);
        }

        public bool DeleteLine(int lineIndex) {
            return DeleteLines(lineIndex, lineIndex + 1);
        }

        public bool ReplaceLine(int lineIndex, string newLine) {
            return ReplaceLines(lineIndex, 1, new string[] { newLine });
        }

        public bool SetLine(int lineIndex, string content) {
            return ReplaceLine(lineIndex, content ?? "");
        }

        public bool SetLines(int startLine, object lines) {
            string[] lineArray = lines as string[];
            if (lineArray == null || startLine < 0 || startLine >= totalLines)
                return false;

            int linesToReplace = Math.Min(lineArray.Length, totalLines - startLine);
            
            if (lineArray.Length > linesToReplace) {
                string[] replacementLines = new string[linesToReplace];
                string[] insertionLines = new string[lineArray.Length - linesToReplace];
                
                Array.Copy(lineArray, 0, replacementLines, 0, linesToReplace);
                Array.Copy(lineArray, linesToReplace, insertionLines, 0, insertionLines.Length);
                
                bool success = ReplaceLines(startLine, linesToReplace, replacementLines);
                
                if (success && insertionLines.Length > 0) {
                    success = InsertLines(startLine + linesToReplace, insertionLines);
                }
                
                return success;
            } else {
                return ReplaceLines(startLine, lineArray.Length, lineArray);
            }
        }

        public bool UpdateLine(int lineIndex, string content) {
            return SetLine(lineIndex, content);
        }

        public bool SetLineRange(int startLine, int endLine, object lines) {
            string[] lineArray = lines as string[];
            if (lineArray == null || startLine < 0 || endLine > totalLines || startLine >= endLine)
                return false;

            int lineCount = endLine - startLine;
            return ReplaceLines(startLine, lineCount, lineArray);
        }

        public bool ReplaceLines(int startLine, int lineCount, string[] newLines) {
            if (startLine < 0 || startLine + lineCount > totalLines || lineCount < 0)
                return false;

            var splitResult = SplitAtLine(root, startLine);
            
            var rightSplit = SplitAtLine(splitResult.Right, lineCount);
            
            LineNode newNode = null;
            if (newLines.Length > 0) {
                newNode = CreateBalancedTree(newLines, 0, newLines.Length - 1);
            }
            
            LineNode result = ConcatNodes(splitResult.Left, newNode);
            root = ConcatNodes(result, rightSplit.Right);
            
            totalLines = totalLines - lineCount + newLines.Length;
            RecalculateTotalLength();
            
            return true;
        }

        public string GetLine(int lineIndex) {
            if (lineIndex < 0 || lineIndex >= totalLines)
                return string.Empty;

            return GetLineFromNode(root, lineIndex);
        }

        public object GetLines(int startLine, int lineCount) {
            if (startLine < 0 || startLine >= totalLines || lineCount <= 0)
                return new string[0];

            int endLine = Math.Min(startLine + lineCount, totalLines);
            string[] lines = new string[endLine - startLine];
            
            for (int i = 0; i < lines.Length; i++) {
                lines[i] = GetLine(startLine + i);
            }
            
            return lines;
        }

        public bool InsertLine(int lineIndex, string lineText) {
            if (lineIndex < 0 || lineIndex > totalLines)
                return false;

            return ReplaceLines(lineIndex, 0, new string[] { lineText });
        }

        public bool InsertLines(int lineIndex, object lines) {
            string[] lineArray = lines as string[];
            if (lineArray == null || lineIndex < 0 || lineIndex > totalLines)
                return false;

            return ReplaceLines(lineIndex, 0, lineArray);
        }

        public int GetLineLength(int lineIndex) {
            if (lineIndex < 0 || lineIndex >= totalLines)
                return 0;

            return GetLine(lineIndex).Length;
        }

        public string GetText() {
            if (root == null || totalLines == 0)
                return string.Empty;
                
            StringBuilder sb = new StringBuilder(totalLength + totalLines);
            
            for (int i = 0; i < totalLines; i++) {
                sb.Append(GetLine(i));
                if (i < totalLines - 1)
                    sb.Append('\n');
            }
            
            return sb.ToString();
        }

        public void SetText(string text) {
            if (text == null)
                text = string.Empty;
                
            string[] lines = text.Split('\n');
            
            if (lines.Length == 0 || (lines.Length == 1 && lines[0] == "")) {
                root = new LineNode(new string[] { "" });
                totalLines = 1;
                totalLength = 0;
                return;
            }
            
            root = CreateBalancedTree(lines, 0, lines.Length - 1);
            totalLines = lines.Length;
            RecalculateTotalLength();
        }
        
        public void SetTextFromChunks(object chunks) {
            string[] textChunks = chunks as string[];
            if (textChunks == null || textChunks.Length == 0) {
                SetText("");
                return;
            }
            
            StringBuilder sb = new StringBuilder();
            foreach (string chunk in textChunks) {
                if (!string.IsNullOrEmpty(chunk)) {
                    sb.Append(chunk);
                }
            }
            
            SetText(sb.ToString());
        }

        public void AppendText(string text) {
            if (string.IsNullOrEmpty(text))
                return;
                
            string[] newLines = text.Split('\n');
            
            if (newLines.Length == 1) {
                if (totalLines > 0) {
                    string lastLine = GetLine(totalLines - 1);
                    ReplaceLine(totalLines - 1, lastLine + text);
                } else {
                    InsertLine(0, text);
                }
            } else {
                if (totalLines > 0) {
                    string lastLine = GetLine(totalLines - 1);
                    ReplaceLine(totalLines - 1, lastLine + newLines[0]);
                    
                    string[] remainingLines = new string[newLines.Length - 1];
                    Array.Copy(newLines, 1, remainingLines, 0, remainingLines.Length);
                    InsertLines(totalLines, remainingLines);
                } else {
                    InsertLines(0, newLines);
                }
            }
        }

        public object GetLineRange(int startLine, int endLine) {
            if (startLine < 0 || startLine >= totalLines)
                return new string[0];
                
            endLine = Math.Min(endLine, totalLines);
            if (endLine <= startLine)
                return new string[0];
                
            return GetLines(startLine, endLine - startLine);
        }

        private class LineSplitResult {
            public LineNode Left { get; set; }
            public LineNode Right { get; set; }
        }

        private class LineColumnPosition {
            public int Line { get; set; }
            public int Column { get; set; }
        }

        private LineSplitResult SplitAtLine(LineNode node, int lineIndex) {
            if (node == null)
                return new LineSplitResult { Left = null, Right = null };

            if (lineIndex == 0)
                return new LineSplitResult { Left = null, Right = node };

            if (lineIndex >= node.LineCount)
                return new LineSplitResult { Left = node, Right = null };

            if (node.Lines != null) {
                if (lineIndex >= node.Lines.Length)
                    return new LineSplitResult { Left = node, Right = null };

                string[] leftLines = new string[lineIndex];
                string[] rightLines = new string[node.Lines.Length - lineIndex];
                
                Array.Copy(node.Lines, 0, leftLines, 0, lineIndex);
                Array.Copy(node.Lines, lineIndex, rightLines, 0, rightLines.Length);
                
                return new LineSplitResult {
                    Left = leftLines.Length > 0 ? new LineNode(leftLines) : null,
                    Right = rightLines.Length > 0 ? new LineNode(rightLines) : null
                };
            } else {
                int leftLineCount = node.Left?.LineCount ?? 0;
                
                if (lineIndex < leftLineCount) {
                    LineSplitResult splitLeft = SplitAtLine(node.Left, lineIndex);
                    return new LineSplitResult {
                        Left = splitLeft.Left,
                        Right = ConcatNodes(splitLeft.Right, node.Right)
                    };
                } else {
                    LineSplitResult splitRight = SplitAtLine(node.Right, lineIndex - leftLineCount);
                    return new LineSplitResult {
                        Left = ConcatNodes(node.Left, splitRight.Left),
                        Right = splitRight.Right
                    };
                }
            }
        }

        private string GetLineFromNode(LineNode node, int lineIndex) {
            if (node == null || lineIndex < 0)
                return string.Empty;

            if (node.Lines != null) {
                if (lineIndex < node.Lines.Length)
                    return node.Lines[lineIndex];
                return string.Empty;
            } else {
                int leftLineCount = node.Left?.LineCount ?? 0;
                
                if (lineIndex < leftLineCount) {
                    return GetLineFromNode(node.Left, lineIndex);
                } else {
                    return GetLineFromNode(node.Right, lineIndex - leftLineCount);
                }
            }
        }

        private LineColumnPosition GetLineAndColumnFromPosition(int position) {
            if (position <= 0)
                return new LineColumnPosition { Line = 0, Column = 0 };

            int currentPos = 0;
            for (int line = 0; line < totalLines; line++) {
                string lineText = GetLine(line);
                int lineEndPos = currentPos + lineText.Length;
                
                if (position <= lineEndPos) {
                    return new LineColumnPosition { Line = line, Column = position - currentPos };
                }
                
                currentPos = lineEndPos + 1;
            }
            
            return new LineColumnPosition { Line = totalLines - 1, Column = GetLine(totalLines - 1).Length };
        }

        private int GetPosition(int lineIndex, int columnIndex) {
            int pos = 0;
            for (int i = 0; i < lineIndex; i++) {
                pos += GetLine(i).Length + 1;
            }
            pos += columnIndex;
            return pos;
        }

        private LineNode ConcatNodes(LineNode left, LineNode right) {
            if (left == null)
                return right;
                
            if (right == null)
                return left;

            if (left.Lines != null && right.Lines != null &&
                left.LineCount + right.LineCount <= MAX_LINES_PER_NODE) {
                string[] mergedLines = new string[left.LineCount + right.LineCount];
                Array.Copy(left.Lines, 0, mergedLines, 0, left.LineCount);
                Array.Copy(right.Lines, 0, mergedLines, left.LineCount, right.LineCount);
                return new LineNode(mergedLines);
            }

            return new LineNode(left, right);
        }

        private LineNode CreateBalancedTree(string[] lines, int start, int end) {
            if (start > end)
                return null;
                
            if (end - start + 1 <= MAX_LINES_PER_NODE) {
                string[] nodeLines = new string[end - start + 1];
                Array.Copy(lines, start, nodeLines, 0, nodeLines.Length);
                return new LineNode(nodeLines);
            }
            
            int mid = (start + end) / 2;
            return new LineNode(
                CreateBalancedTree(lines, start, mid),
                CreateBalancedTree(lines, mid + 1, end)
            );
        }

        private void RecalculateTotalLength() {
            totalLength = CalculateNodeLength(root);
        }

        private int CalculateNodeLength(LineNode node) {
            if (node == null)
                return 0;
                
            if (node.Lines != null) {
                int length = 0;
                for (int i = 0; i < node.Lines.Length; i++) {
                    length += node.Lines[i].Length;
                    if (i < node.Lines.Length - 1)
                        length += 1;
                }
                return length;
            } else {
                return CalculateNodeLength(node.Left) + CalculateNodeLength(node.Right);
            }
        }

        public int FindText(string searchText, int startPosition, bool caseSensitive) {
            if (string.IsNullOrEmpty(searchText) || startPosition < 0 || startPosition >= totalLength)
                return -1;
                
            var startLineCol = GetLineAndColumnFromPosition(startPosition);
            string searchTarget = caseSensitive ? searchText : searchText.ToLower();
            
            for (int lineIndex = startLineCol.Line; lineIndex < totalLines; lineIndex++) {
                string line = GetLine(lineIndex);
                string searchLine = caseSensitive ? line : line.ToLower();
                
                int startCol = (lineIndex == startLineCol.Line) ? startLineCol.Column : 0;
                int foundIndex = searchLine.IndexOf(searchTarget, startCol);
                
                if (foundIndex >= 0) {
                    return GetPosition(lineIndex, foundIndex);
                }
            }
            
            return -1;
        }

        public int FindInLine(int lineIndex, string searchText, int startColumn, bool caseSensitive) {
            if (lineIndex < 0 || lineIndex >= totalLines || string.IsNullOrEmpty(searchText))
                return -1;
                
            string line = GetLine(lineIndex);
            if (startColumn >= line.Length)
                return -1;
                
            string searchLine = caseSensitive ? line : line.ToLower();
            string searchTarget = caseSensitive ? searchText : searchText.ToLower();
            
            return searchLine.IndexOf(searchTarget, Math.Max(0, startColumn));
        }

        public long GetMemoryUsage() {
            return EstimateNodeMemory(root);
        }

        private long EstimateNodeMemory(LineNode node) {
            if (node == null)
                return 0;
                
            long memory = 48;
            
            if (node.Lines != null) {
                memory += node.Lines.Length * 8;
                foreach (string line in node.Lines) {
                    memory += line.Length * 2;
                    memory += 24;
                }
            }
            
            memory += EstimateNodeMemory(node.Left);
            memory += EstimateNodeMemory(node.Right);
            
            return memory;
        }

        public bool SplitLine(int lineIndex, int column) {
            if (lineIndex < 0 || lineIndex >= totalLines)
                return false;
                
            string line = GetLine(lineIndex);
            if (column < 0 || column > line.Length)
                return false;
                
            string firstPart = line.Substring(0, column);
            string secondPart = line.Substring(column);
            
            return ReplaceLines(lineIndex, 1, new string[] { firstPart, secondPart });
        }

        public bool JoinLines(int lineIndex) {
            if (lineIndex < 0 || lineIndex >= totalLines - 1)
                return false;
                
            string firstLine = GetLine(lineIndex);
            string secondLine = GetLine(lineIndex + 1);
            string joinedLine = firstLine + secondLine;
            
            return ReplaceLines(lineIndex, 2, new string[] { joinedLine });
        }

        private object GetStats() {
            int charCount = 0;
            int nonEmptyLines = 0;

            for (int i = 0; i < totalLines; i++) {
                string line = GetLine(i);
                charCount += line.Length;

                if (!string.IsNullOrEmpty(line) && line.Trim().Length > 0) {
                    nonEmptyLines++;
                }
            }

            return new {
                LineCount = totalLines,
                Width = Width,
                CharacterCount = charCount,
                NonEmptyLines = nonEmptyLines,
                MemoryUsage = GetMemoryUsage()
            };
        }

        private int CalculateWidth() {
            int maxWidth = 0;
            for (int i = 0; i < totalLines; i++) {
                maxWidth = Math.Max(maxWidth, GetLine(i).Length);
            }
            return maxWidth;
        }

        public bool IsLineEmpty(int lineIndex) {
            if (lineIndex < 0 || lineIndex >= totalLines)
                return true;
                
            string line = GetLine(lineIndex);
            return string.IsNullOrEmpty(line) || line.Trim().Length == 0;
        }

        public int GetLineIndentation(int lineIndex) {
            if (lineIndex < 0 || lineIndex >= totalLines)
                return 0;
                
            string line = GetLine(lineIndex);
            int indent = 0;
            
            for (int i = 0; i < line.Length; i++) {
                if (line[i] == ' ' || line[i] == '\t')
                    indent++;
                else
                    break;
            }
            
            return indent;
        }

        public string GetLineForEditing(int lineIndex) {
            return GetLine(lineIndex);
        }

        public bool CommitEditedLine(int lineIndex, string editedContent) {
            return SetLine(lineIndex, editedContent);
        }

        public int CommitEditedLines(object edits) {
            if (edits == null)
                return 0;

            var editArray = edits as object[];
            if (editArray == null)
                return 0;

            int successCount = 0;
            foreach (var edit in editArray) {
                try {
                    var editType = edit.GetType();
                    var lineIndex = (int)editType.GetProperty("LineIndex").GetValue(edit, null);
                    var content = (string)editType.GetProperty("Content").GetValue(edit, null);
                    
                    if (SetLine(lineIndex, content))
                        successCount++;
                } catch {
                    continue;
                }
            }

            return successCount;
        }

        public bool IsLineModified(int lineIndex, string referenceContent) {
            if (lineIndex < 0 || lineIndex >= totalLines)
                return false;

            string currentContent = GetLine(lineIndex);
            return !string.Equals(currentContent, referenceContent ?? "");
        }

        public object GetLinesForEditing(int startLine, int lineCount) {
            return GetLines(startLine, lineCount);
        }

        public object GetViewportLines(int startLine, int lineCount, int startColumn = 0, int columnCount = -1) {
            if (startLine < 0 || startLine >= totalLines || lineCount <= 0)
                return new string[0];

            int endLine = Math.Min(startLine + lineCount, totalLines);
            string[] viewportLines = new string[endLine - startLine];
            
            for (int i = 0; i < viewportLines.Length; i++) {
                string fullLine = GetLine(startLine + i);
                
                if (startColumn >= fullLine.Length)
                {
                    viewportLines[i] = "";
                } else {
                    int clipStart = Math.Max(0, startColumn);
                    int clipEnd = columnCount > 0 ? 
                        Math.Min(fullLine.Length, startColumn + columnCount) : 
                        fullLine.Length;
                    
                    if (clipEnd > clipStart)
                        viewportLines[i] = fullLine.Substring(clipStart, clipEnd - clipStart);
                    else
                        viewportLines[i] = "";
                }
            }
            
            return viewportLines;
        }

        public object GetWrappedViewport(int startLine, int lineCount, int wrapWidth, int maxDisplayLines) {
            if (startLine < 0 || startLine >= totalLines || lineCount <= 0 || wrapWidth <= 0)
                return new string[0];

            List<string> displayLines = new List<string>();
            int endLine = Math.Min(startLine + lineCount, totalLines);
            
            for (int logicalLine = startLine; logicalLine < endLine && displayLines.Count < maxDisplayLines; logicalLine++) {
                string line = GetLine(logicalLine);
                
                if (line.Length <= wrapWidth) {
                    displayLines.Add(line);
                } else {
                    for (int pos = 0; pos < line.Length && displayLines.Count < maxDisplayLines; pos += wrapWidth) {
                        int chunkLength = Math.Min(wrapWidth, line.Length - pos);
                        displayLines.Add(line.Substring(pos, chunkLength));
                    }
                }
            }
            
            return displayLines.ToArray();
        }

        public object GetWordWrappedViewport(int startLine, int lineCount, int wrapWidth, int maxDisplayLines) {
            if (startLine < 0 || startLine >= totalLines || lineCount <= 0 || wrapWidth <= 0)
                return new string[0];

            List<string> displayLines = new List<string>();
            int endLine = Math.Min(startLine + lineCount, totalLines);
            
            for (int logicalLine = startLine; logicalLine < endLine && displayLines.Count < maxDisplayLines; logicalLine++) {
                string line = GetLine(logicalLine);
                
                if (line.Length <= wrapWidth) {
                    displayLines.Add(line);
                } else {
                    WrapLineAtWords(line, wrapWidth, displayLines, maxDisplayLines);
                }
            }
            
            return displayLines.ToArray();
        }

        public object GetRectangularViewport(int startLine, int endLine, int startColumn, int endColumn) {
            if (startLine < 0 || endLine > totalLines || startLine >= endLine || 
                startColumn < 0 || endColumn <= startColumn)
                return new string[0];
            
            string[] segments = new string[endLine - startLine];
            
            for (int i = 0; i < segments.Length; i++) {
                string line = GetLine(startLine + i);
                
                if (startColumn >= line.Length) {
                    segments[i] = "";
                } else {
                    int actualEndCol = Math.Min(endColumn, line.Length);
                    if (actualEndCol > startColumn)
                        segments[i] = line.Substring(startColumn, actualEndCol - startColumn);
                    else
                        segments[i] = "";
                }
            }
            
            return segments;
        }

        public object GetViewportInfo(int startLine, int lineCount, int startColumn = 0, int columnCount = -1) {
            if (startLine < 0 || startLine >= totalLines) {
                return new {
                    IsValid = false,
                    ActualStartLine = startLine,
                    ActualLineCount = 0,
                    MaxLineLength = 0,
                    HasLongLines = false,
                    TotalCharacters = 0,
                    RequiresHorizontalScroll = false
                };
            }

            int actualEndLine = Math.Min(startLine + lineCount, totalLines);
            int actualLineCount = actualEndLine - startLine;
            int maxLineLength = 0;
            int totalChars = 0;
            bool hasLongLines = false;
            
            for (int i = startLine; i < actualEndLine; i++) {
                int lineLength = GetLineLength(i);
                maxLineLength = Math.Max(maxLineLength, lineLength);
                totalChars += lineLength;
                
                if (columnCount > 0 && lineLength > startColumn + columnCount)
                    hasLongLines = true;
            }
            
            return new {
                IsValid = true,
                ActualStartLine = startLine,
                ActualLineCount = actualLineCount,
                MaxLineLength = maxLineLength,
                HasLongLines = hasLongLines,
                TotalCharacters = totalChars,
                RequiresHorizontalScroll = maxLineLength > (columnCount > 0 ? columnCount : int.MaxValue)
            };
        }

        public int GetWrappedLineCount(int startLine, int lineCount, int wrapWidth) {
            if (startLine < 0 || startLine >= totalLines || lineCount <= 0 || wrapWidth <= 0)
                return 0;

            int displayLines = 0;
            int endLine = Math.Min(startLine + lineCount, totalLines);
            
            for (int i = startLine; i < endLine; i++) {
                int lineLength = GetLineLength(i);
                displayLines += Math.Max(1, (lineLength + wrapWidth - 1) / wrapWidth);
            }
            
            return displayLines;
        }

        public object MapDisplayToLogical(int displayLine, int startLogicalLine, int wrapWidth) {
            if (displayLine < 0 || wrapWidth <= 0 || startLogicalLine < 0 || startLogicalLine >= totalLines) {
                return new { LogicalLine = -1, Column = 0, IsValid = false };
            }

            int currentDisplayLine = 0;
            
            for (int logicalLine = startLogicalLine; logicalLine < totalLines; logicalLine++) {
                int lineLength = GetLineLength(logicalLine);
                int linesForThisLogical = Math.Max(1, (lineLength + wrapWidth - 1) / wrapWidth);
                
                if (currentDisplayLine + linesForThisLogical > displayLine) {
                    int lineOffset = displayLine - currentDisplayLine;
                    int column = lineOffset * wrapWidth;
                    
                    return new {
                        LogicalLine = logicalLine, 
                        Column = Math.Min(column, lineLength),
                        IsValid = true 
                    };
                }
                
                currentDisplayLine += linesForThisLogical;
            }
            
            return new { LogicalLine = -1, Column = 0, IsValid = false };
        }

        private void WrapLineAtWords(string line, int wrapWidth, List<string> displayLines, int maxDisplayLines) {
            if (displayLines.Count >= maxDisplayLines)
                return;

            int pos = 0;
            while (pos < line.Length && displayLines.Count < maxDisplayLines) {
                int endPos = Math.Min(pos + wrapWidth, line.Length);
                
                if (endPos < line.Length) {
                    int breakPoint = FindWordBreak(line, pos, endPos);
                    if (breakPoint > pos)
                        endPos = breakPoint;
                }
                
                displayLines.Add(line.Substring(pos, endPos - pos));
                pos = endPos;
                
                while (pos < line.Length && (line[pos] == ' ' || line[pos] == '\t'))
                    pos++;
            }
        }

        private int FindWordBreak(string line, int start, int maxEnd) {
            for (int i = maxEnd - 1; i > start; i--) {
                char c = line[i];
                if (c == ' ' || c == '\t' || c == '-' || c == '.') {
                    return i + 1;
                }
            }
            
            return maxEnd;
        }

    }
}