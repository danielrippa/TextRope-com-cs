using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Text {
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.AutoDispatch)]
    [Guid("A7B3C56D-4E91-5B74-8D73-D78A5D763A17")]
    [ProgId("Text.RopeFile")]
    public class RopeFile {
        private const int DEFAULT_CHUNK_SIZE = 8192;
        
        private string currentFilename;
        private FileStream currentStream;
        private long totalFileSize;
        private long bytesLoaded;
        private bool isLoadingComplete;
        private Encoding fileEncoding;
        private byte[] pendingBytes;
        private int pendingBytesCount;

        private int chunkSize = DEFAULT_CHUNK_SIZE;

        public string LoadFirstChunk(string filename, int chunkSizeKB = 8) {
            try {
                CloseLoad();
                
                this.chunkSize = chunkSizeKB * 1024;
                currentFilename = filename;
                currentStream = new FileStream(filename, FileMode.Open, FileAccess.Read);
                totalFileSize = currentStream.Length;
                bytesLoaded = 0;
                isLoadingComplete = (totalFileSize == 0);
                fileEncoding = DetectEncoding(currentStream);
                pendingBytes = new byte[4];
                pendingBytesCount = 0;
                
                return LoadChunk();
            } catch {
                CloseLoad();
                return string.Empty;
            }
        }

        public string LoadNextChunk() {
            return LoadChunk();
        }

        private string LoadChunk() {
            if (currentStream == null || isLoadingComplete)
                return string.Empty;
                
            try {
                byte[] buffer = new byte[this.chunkSize + 4];
                int bytesRead = currentStream.Read(buffer, 0, this.chunkSize);
                
                if (bytesRead == 0) {
                    isLoadingComplete = true;
                    
                    string finalChunk = string.Empty;
                    if (pendingBytesCount > 0) {
                        finalChunk = fileEncoding.GetString(pendingBytes, 0, pendingBytesCount);
                        pendingBytesCount = 0;
                    }
                    
                    CloseLoad();
                    return finalChunk;
                }
                
                bytesLoaded += bytesRead;
                
                byte[] completeBuffer = new byte[pendingBytesCount + bytesRead];
                if (pendingBytesCount > 0) {
                    Array.Copy(pendingBytes, 0, completeBuffer, 0, pendingBytesCount);
                }
                Array.Copy(buffer, 0, completeBuffer, pendingBytesCount, bytesRead);
                
                int validBytes = completeBuffer.Length;
                pendingBytesCount = 0;
                
                if (!isLoadingComplete) {
                    validBytes = FindSafeCharacterBoundary(completeBuffer, completeBuffer.Length);
                    
                    if (validBytes < completeBuffer.Length) {
                        pendingBytesCount = completeBuffer.Length - validBytes;
                        Array.Copy(completeBuffer, validBytes, pendingBytes, 0, pendingBytesCount);
                    }
                }
                
                string chunk = fileEncoding.GetString(completeBuffer, 0, validBytes);
                
                if (bytesLoaded >= totalFileSize) {
                    isLoadingComplete = true;
                    CloseLoad();
                }
                
                return chunk;
            } catch {
                isLoadingComplete = true;
                CloseLoad();
                return string.Empty;
            }
        }

        public bool IsLoadingComplete() {
            return isLoadingComplete;
        }

        public int GetProgress() {
            if (totalFileSize == 0)
                return 100;
                
            return (int)((bytesLoaded * 100) / totalFileSize);
        }

        public long GetTotalFileSize() {
            return totalFileSize;
        }

        public long GetBytesLoaded() {
            return bytesLoaded;
        }

        private void CloseLoad() {
            if (currentStream != null) {
                currentStream.Close();
                currentStream.Dispose();
                currentStream = null;
            }
            
            currentFilename = null;
            totalFileSize = 0;
            bytesLoaded = 0;
            isLoadingComplete = false;
            fileEncoding = null;
            pendingBytes = null;
            pendingBytesCount = 0;
        }

        public bool WriteFile(string filename, string content) {
            try {
                using (StreamWriter writer = new StreamWriter(filename, false, Encoding.UTF8)) {
                    writer.Write(content);
                }
                return true;
            } catch {
                return false;
            }
        }

        public string GetEncoding() {
            if (fileEncoding == null)
                return "Unknown";
                
            if (fileEncoding == Encoding.UTF8)
                return "UTF-8";
            else if (fileEncoding == Encoding.Unicode)
                return "UTF-16 LE";
            else if (fileEncoding == Encoding.BigEndianUnicode)
                return "UTF-16 BE";
            else if (fileEncoding == Encoding.UTF32)
                return "UTF-32 LE";
            else
                return fileEncoding.EncodingName;
        }

        private int FindSafeCharacterBoundary(byte[] buffer, int length) {
            if (length == 0)
                return 0;
                
            if (fileEncoding == Encoding.UTF8) {
                return FindUTF8Boundary(buffer, length);
            }
            else if (fileEncoding == Encoding.Unicode || fileEncoding == Encoding.BigEndianUnicode) {
                return FindUTF16Boundary(buffer, length);
            } else if (fileEncoding == Encoding.UTF32) {
                return FindUTF32Boundary(buffer, length);
            }
            
            return length;
        }

        private int FindUTF8Boundary(byte[] buffer, int length) {
            if (length == 0)
                return 0;
                
            for (int i = length - 1; i >= Math.Max(0, length - 4); i--) {
                byte b = buffer[i];
                
                if (b < 0x80 || (b & 0xC0) == 0xC0) {
                    if (IsValidUTF8SequenceStart(buffer, i, length)) {
                        return i + 1;
                    }
                }
            }
            
            return length;
        }

        private int FindUTF16Boundary(byte[] buffer, int length) {
            if (length < 2)
                return 0;
                
            int alignedLength = (length / 2) * 2;
            
            if (alignedLength >= 2) {
                int lastCharPos = alignedLength - 2;
                ushort lastChar;
                
                if (fileEncoding == Encoding.Unicode) {
                    lastChar = (ushort)(buffer[lastCharPos] | (buffer[lastCharPos + 1] << 8));
                } else {
                    lastChar = (ushort)((buffer[lastCharPos] << 8) | buffer[lastCharPos + 1]);
                }
                
                if (lastChar >= 0xD800 && lastChar <= 0xDBFF) {
                    if (alignedLength >= 4) {
                        return alignedLength - 2;
                    } else {
                        return 0;
                    }
                }
            }
            
            return alignedLength;
        }

        private int FindUTF32Boundary(byte[] buffer, int length) {
            return (length / 4) * 4;
        }

        private bool IsValidUTF8SequenceStart(byte[] buffer, int pos, int length) {
            if (pos >= length)
                return false;
                
            byte b = buffer[pos];
            
            if (b < 0x80)
                return true;
                
            int expectedLength;
            if ((b & 0xE0) == 0xC0) expectedLength = 2;
            else if ((b & 0xF0) == 0xE0) expectedLength = 3;
            else if ((b & 0xF8) == 0xF0) expectedLength = 4;
            else return false;
            
            if (pos + expectedLength > length)
                return false;
                
            for (int i = 1; i < expectedLength; i++) {
                if ((buffer[pos + i] & 0xC0) != 0x80)
                    return false;
            }
            
            return true;
        }

        private Encoding DetectEncoding(FileStream stream) {
            long originalPosition = stream.Position;
            
            byte[] sample = new byte[Math.Min(4096, stream.Length)];
            int bytesRead = stream.Read(sample, 0, sample.Length);
            stream.Position = originalPosition;
            
            if (bytesRead == 0)
                return Encoding.UTF8;
            
            if (bytesRead >= 3 && sample[0] == 0xEF && sample[1] == 0xBB && sample[2] == 0xBF)
                return Encoding.UTF8;
            if (bytesRead >= 2 && sample[0] == 0xFF && sample[1] == 0xFE)
                return Encoding.Unicode;
            if (bytesRead >= 2 && sample[0] == 0xFE && sample[1] == 0xFF)
                return Encoding.BigEndianUnicode;
            if (bytesRead >= 4 && sample[0] == 0xFF && sample[1] == 0xFE && sample[2] == 0x00 && sample[3] == 0x00)
                return Encoding.UTF32;
            
            return Encoding.UTF8;
        }

        public void Dispose() {
            CloseLoad();
        }

        ~RopeFile() {
            CloseLoad();
        }
    }
}