using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WW.VV.Core.APIs
{
    public struct BufferAdapter
    {
        private readonly byte[]? m_Managed = null;
        public IntPtr? Native { get; init; }

        public BufferAdapter(byte[] bytes)
        {
            m_Managed = bytes;
            Native = IntPtr.Zero;
        }

        public BufferAdapter(IntPtr buffer, nint length)
        {
            m_Managed = null;
            Native = buffer;
        }

        public BufferAdapter(IntPtr buffer, uint length)
        {
            m_Managed = null;
            Native = buffer;
        }

        public void CopyFrom(byte[] source, uint sourceOffset, uint destinationOffset, uint length)
        {
            Debug.Assert(sourceOffset <= int.MaxValue);
            Debug.Assert(length <= int.MaxValue);

            if (m_Managed != null)
            {
                Debug.Assert(destinationOffset <= int.MaxValue);

                Buffer.BlockCopy(source, (int) sourceOffset, m_Managed, (int) destinationOffset, (int) length);
            }
            else
            {
                System.Runtime.InteropServices.Marshal.Copy(source, (int) sourceOffset, new IntPtr(Native.Value.ToInt64() + destinationOffset), (int) length);
            }
        }

        public void CopyTo(byte[] destination, uint sourceOffset, uint destinationOffset, uint length)
        {
            if (m_Managed != null)
            {
                Debug.Assert(sourceOffset <= int.MaxValue, "Source offset too large");
                Debug.Assert(destinationOffset <= int.MaxValue, "Target offset too large");
                Debug.Assert(length <= int.MaxValue, "Length too large");

                Buffer.BlockCopy(m_Managed, (int)sourceOffset, destination, (int)destinationOffset, (int) length);
            }
            else if (Native != null)
            {
                Debug.Assert(destinationOffset <= int.MaxValue, "Target offset too large");
                Debug.Assert(length <= int.MaxValue, "Length too large");
                Debug.Assert(long.MaxValue - Native.Value >= sourceOffset, "Source offset too large");

                IntPtr actualSourceOffset = new(Native.Value.ToInt64() + sourceOffset);

                System.Runtime.InteropServices.Marshal.Copy(actualSourceOffset, destination, (int) destinationOffset, (int) length);
            }
            else
            {
                throw new InvalidOperationException("Copying from BufferAdapter with invalid content.");
            }
        }

        /// <summary>
        /// Copies content from buffer range to target buffer range if target buffer does not contain the same content already.
        /// </summary>
        /// <returns>True if copy was performed, false if content matched already and copy was necessary.</returns>
        public bool CopyToIfNecessary(byte[] destination, uint offset, uint destinationOffset, uint length, uint maxDestinationBytesToConsider)
        {
            if (maxDestinationBytesToConsider >= destinationOffset + length)
            {
                if (CheckContentMatches(destination, offset, destinationOffset, length))
                {
                    return false;
                }
            }
            // Else destination does not contain enough content for comparison

            CopyTo(destination, offset, destinationOffset, length);

            return true;
        }

        private readonly bool CheckContentMatches(byte[] content, uint offset, uint contentOffset, uint length)
        {
            Debug.Assert(length <= int.MaxValue, "Length too large");

            if (m_Managed != null)
            {
                Debug.Assert(offset <= int.MaxValue, "Source offset too large");
                Debug.Assert(contentOffset <= int.MaxValue, "Target offset too large");

                return m_Managed.AsSpan().Slice((int) offset, (int) length).SequenceEqual(content.AsSpan((int) contentOffset, (int) length));
            }
            else if (Native != null)
            {
                Debug.Assert(contentOffset <= int.MaxValue, "Target offset too large");
                Debug.Assert(long.MaxValue - Native.Value >= offset, "Source offset too large");

                IntPtr actualSourceOffset = new(Native.Value.ToInt64() + offset);

                unsafe
                {
                    var span = new ReadOnlySpan<byte>((void*) actualSourceOffset, (int) length);

                    return content.AsSpan((int)contentOffset, (int)length).SequenceEqual(span);
                }
            }
            else
            {
                throw new InvalidOperationException("Comparing with BufferAdapter with invalid content.");
            }
        }

        [DllImport("msvcrt.dll", EntryPoint = "memset", CallingConvention = CallingConvention.Cdecl, SetLastError = false)]
        public static extern IntPtr MemSet(IntPtr dest, int c, int byteCount);

        /// <summary>
        /// Clears given buffer range.
        /// </summary>
        public void Clear(uint offset, uint length)
        {
            // TODO: Performance!!!
            if (m_Managed != null)
            {
                Array.Clear(m_Managed, (int) offset, (int) length);
            }
            else
            {
                if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                {
                    MemSet(IntPtr.Add(Native.Value, (int) offset), 0, (int)length);
                }
                else
                {
                    unsafe
                    {
                        new Span<byte>((void*) IntPtr.Add(Native.Value, (int) offset), (int) length).Fill(0);
                    }
                }
            }
        }
    }

    // public struct
}