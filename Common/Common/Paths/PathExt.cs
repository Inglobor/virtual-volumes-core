using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace WW.Common.IO
{
    /// <summary>
    /// Path handling methods.
    /// </summary>
    public static class PathExt
    {
        private static char PlatformSeparatorChar = Path.DirectorySeparatorChar;
        private static char OppositeSeparatorChar = Path.DirectorySeparatorChar == '/' ? '\\' : '/';
        private static string ParentSegmentString = PlatformSeparatorChar + ".." + PlatformSeparatorChar;
        private static string PlatformSeparatorStringSequence = PlatformSeparatorChar.ToString() + PlatformSeparatorChar.ToString();

        /// <summary>
        /// Canonicalizes physical path to common format (single slash, no relative elements etc.). Path is validated before any edits, to avoid unnecessary string construction.
        /// </summary>
        public static string CanonicalizePhysicalPath(string path)
        {
            if (ValidatePhysicalPath(path))
            {
                return path;
            }

            return CanonicalizePhysicalPathInternal(path);
        }

        /// <summary>
        /// Canonicalizes the path without validating it is canonicalized already.
        /// </summary>
        private static string CanonicalizePhysicalPathInternal(string path)
        {
            string clone = path;

            clone = clone.Replace(OppositeSeparatorChar, PlatformSeparatorChar);

            int checkIndex = 0;

            while (checkIndex != -1)
            {
                checkIndex = clone.IndexOf(PlatformSeparatorStringSequence, checkIndex);

                if (checkIndex != -1)
                {
                    clone = clone.Substring(0, checkIndex) + clone.Substring(checkIndex + 1);
                }
            }

            int? previousBlockStart = null;
            int currentBlockStart = GetNextBlockOffset(clone, -1);

            while (currentBlockStart != clone.Length)
            {
                int nextBlockStart = GetNextBlockOffset(clone, currentBlockStart);

                // If current block is "|.." then eat it and preceding block
                if ((currentBlockStart + 3 == nextBlockStart) && (clone[currentBlockStart + 1] == '.') && (clone[currentBlockStart + 2] == '.'))
                {
                    if (previousBlockStart.HasValue)
                    {
                        clone = clone.Remove(previousBlockStart.Value, nextBlockStart - previousBlockStart.Value);

                        // Reset progress
                        currentBlockStart = GetNextBlockOffset(clone, -1);
                        previousBlockStart = null;
                    }
                    else
                    {
                        // Move on
                        previousBlockStart = currentBlockStart;
                        currentBlockStart = nextBlockStart;
                    }
                }
                else if ((currentBlockStart + 2 == nextBlockStart) && (clone[currentBlockStart + 1] == '.'))
                {
                    clone = clone.Remove(currentBlockStart, nextBlockStart - currentBlockStart);
                    //currentBlockStart stays as is
                }
                else
                {
                    previousBlockStart = currentBlockStart;
                    currentBlockStart = nextBlockStart;
                }
            }

            return clone;
        }

        private static int GetNextBlockOffset(string clone, int currentBlockStart)
        {
            int nextBlockStart = clone.IndexOf(PlatformSeparatorChar, currentBlockStart + 1);

            if (nextBlockStart == -1)
            {
                nextBlockStart = clone.Length;
            }

            return nextBlockStart;
        }

        /// <summary>
        /// Canonicalizes physical path to common format (single slash, no relative elements etc.)
        /// </summary>
        public static bool ValidatePhysicalPath(string path)
        {
            if (path.IndexOf(OppositeSeparatorChar) != -1)
            {
                return false;
            }

            if (path.Contains(ParentSegmentString))
            {
                return false;
            }

            bool isEscaped = false;

            for (int index = 0; index < path.Length; ++index)
            {
                if (path[index] == PlatformSeparatorChar)
                {
                    if (isEscaped)
                    {
                        return false;
                    }

                    isEscaped = true;
                }
                else
                {
                    isEscaped = false;
                }
            }

            return true;
        }

        public static string GetLogicalParentName(string dir)
        {
            int lastSeparator = dir.LastIndexOf('/');
            
            if (lastSeparator == -1)
            {
                return string.Empty;
            }

            while ((lastSeparator > 0) && (dir[lastSeparator - 1] == '/'))
            {
                lastSeparator--;
            }

            return dir.Substring(0, lastSeparator);
        }
        public static ReadOnlySpan<char> GetLogicalParentName(ReadOnlySpan<char> dir)
        {
            int lastSeparator = dir.LastIndexOf('/');

            if (lastSeparator == -1)
            {
                return ReadOnlySpan<char>.Empty;
            }

            while ((lastSeparator > 0) && (dir[lastSeparator - 1] == '/'))
            {
                lastSeparator--;
            }

            return dir.Slice(0, lastSeparator);
        }
        public static ReadOnlySpan<char> GetLogicalFileName(ReadOnlySpan<char> path)
        {
            int lastSeparator = path.LastIndexOf('/');

            if (lastSeparator == -1)
            {
                return path;
            }

            return path.Slice(lastSeparator + 1);
        }
    }
}
