using System.Collections;
using System.Diagnostics;

namespace WW.VV.Core.Stores
{
    struct FileBlockSourceContext
    {
        public FileBlockSourceContext(InFrameLayerContext current, FileBlockPlacement value)
        {
            SourceContext = current;
            StreamInfo = value;
        }

        //public FileBlockKey Key { get; init; }

        /// <summary>
        /// Frame/layer context providing the content.
        /// </summary>
        public InFrameLayerContext SourceContext { get; set; }

        /// <summary>
        /// Logical offset of the content within the stream.
        /// </summary>
        public FileBlockPlacement StreamInfo { get; init; }
    }

    class FrameApplicationContext : IEnumerable<(FileBlockKey Key, FileBlockSourceContext Source)>
    {
        private readonly List<FrameContext> m_Frames = new();
        #region IEnumerable

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        public IEnumerator<(FileBlockKey Key, FileBlockSourceContext Source)> GetEnumerator()
        {
            if (m_Frames.Count == 0)
            {
                throw new InvalidOperationException();
            }

            if (m_Frames.Count == 1)
            {
                return new SingleFrameEnumerator(m_Frames.First());
            }

            Dictionary<FileBlockKey, FileBlockSourceContext> blocks = new();

            foreach (var frame in m_Frames.OrderBy(f => f.ID))
            {
                frame.AddContentInfo(blocks);
            }

            return new MultiFrameEnumerator(blocks);
        }
        #endregion

        /// <summary>
        /// Enumerates blocks to apply when the source is single frame.
        /// </summary>
        class SingleFrameEnumerator : IEnumerator<(FileBlockKey, FileBlockSourceContext)>
        {
            private readonly FrameContext m_FrameContext;

            private readonly IEnumerator<InFrameLayerContext> m_ContextEnumerator;
            private Dictionary<FileBlockKey, FileBlockPlacement>.Enumerator m_BlockEnumerator;

            public SingleFrameEnumerator(FrameContext frameContext)
            {
                m_FrameContext = frameContext;
                m_ContextEnumerator = m_FrameContext.GetContextEnumerator();

                bool contextValid = m_ContextEnumerator.MoveNext();

                Debug.Assert(contextValid);
                m_BlockEnumerator = m_ContextEnumerator.Current.GetBlockEnumerator();
            }

            public (FileBlockKey, FileBlockSourceContext) Current => (m_BlockEnumerator.Current.Key, new FileBlockSourceContext(m_ContextEnumerator.Current, m_BlockEnumerator.Current.Value));

            object IEnumerator.Current => Current;

            public void Dispose()
            {
                m_BlockEnumerator.Dispose();
                m_ContextEnumerator.Dispose();
            }

            public bool MoveNext()
            {
                if (m_BlockEnumerator.MoveNext() == true)
                {
                    return true;
                }

                if (m_ContextEnumerator.MoveNext() == true)
                {
                    m_BlockEnumerator.Dispose();
                    m_BlockEnumerator = m_ContextEnumerator.Current.GetBlockEnumerator();

                    return m_BlockEnumerator.MoveNext();
                }

                return false;
            }

            public void Reset()
            {
                m_ContextEnumerator.Reset();

                bool contextValid = m_ContextEnumerator.MoveNext();

                Debug.Assert(contextValid);
                m_BlockEnumerator.Dispose();
                m_BlockEnumerator = m_ContextEnumerator.Current.GetBlockEnumerator();
            }
        }

        class MultiFrameEnumerator : IEnumerator<(FileBlockKey, FileBlockSourceContext)>
        {
            private readonly Dictionary<FileBlockKey, FileBlockSourceContext> m_Blocks;
            private Dictionary<FileBlockKey, FileBlockSourceContext>.Enumerator m_Enumerator;

            public MultiFrameEnumerator(Dictionary<FileBlockKey, FileBlockSourceContext> blocks)
            {
                m_Blocks = blocks;
                m_Enumerator = m_Blocks.GetEnumerator();
            }

            public (FileBlockKey, FileBlockSourceContext) Current => (m_Enumerator.Current.Key, m_Enumerator.Current.Value);

            object IEnumerator.Current => Current;

            public void Dispose()
            {
                m_Enumerator.Dispose();
            }

            public bool MoveNext()
            {
                return m_Enumerator.MoveNext();
            }

            public void Reset()
            {
                m_Enumerator.Dispose();
                m_Enumerator = m_Blocks.GetEnumerator();
            }
        }

        public void RegisterFrame(FrameContext frame)
        {
            m_Frames.Add(frame);
        }
        public void RegisterFrames(IEnumerable<FrameContext> frames)
        {
            foreach (var frame in frames)
            {
                RegisterFrame(frame);
            }
        }
    }
}
