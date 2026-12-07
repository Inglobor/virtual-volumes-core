using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

using WW.VV.Wrappers.Common;

using WW.VV.Core;
using WW.VV.Tests.Common;
using WW.VV.Tests.Common.Attributes;
using System.Linq;
using System.Diagnostics.CodeAnalysis;

namespace WW.VV.Tests.Integration.Default
{
    [TestClass]
    public class ParallelFiles : TestCaseBase
    {
        [TestMethod("[NTFS] Create large number of files in directory structure in parallel")]
        public void ParallelFiles_NTFS()
        {
            RunTest(CreateFilesInParallel, Wrappers.NTFS.Factory.CreateMinimalWrapper);
        }

        [TestCase(Label = "Create large number of files in directory structure in parallel")]
        [SetupRequirement(SetupRequirements.EmptyWorkspace)]
        [SetupRequirement(SetupRequirements.WriteableWorkspace)]
        public static void CreateFilesInParallel(IFileSystemWrapper fileSystem)
        {
            // Generate the tree in memory
            GenContext context = new();

            //context.GenerateContent(250000);
            context.GenerateContent();

            Thread[] threads = new Thread[32];

            for (int idx = 0; idx < threads.Length; ++idx)
            {
                threads[idx] = new(() => GenThreadProc(context, fileSystem))
                {
                    Name = $"FS gen thread #{idx}"
                };

                threads[idx].Start();
            }

            for (int idx = 0; idx < threads.Length; ++idx)
            {
                threads[idx].Join();
            }
        }
        private static void GenThreadProc(GenContext context, IFileSystemWrapper fileSystem)
        {
            while (true)
            {
                if (context.TryGetNext(out GenNode? node) == false)
                {
                    return;
                }

                if (node.Parent == null)
                {
                    node.IsReady = true;

                    continue;
                }

                while (node.Parent!.IsReady == false)
                {
                    Thread.Yield();
                }

                string fullPath = node.Path;

                if (node is GenFileNode)
                {
                    var accessor = fileSystem.CreateFile(fullPath, DesiredAccess.GenericWrite, DesiredShare.Any, CreationDisposition.OpenAlways, CreationOptions.Normal, out ErrorCode error);

                    Assert.IsNotNull(accessor);
                    Assert.IsTrue(error == ErrorCode.Success || error == ErrorCode.AlreadyExists);

                    accessor?.Dispose();
                }
                else
                {
                    var accessor = fileSystem.CreateDirectory(fullPath, out ErrorCode error);

                    if (accessor == null)
                    {
                        Assert.IsTrue(error == ErrorCode.AlreadyExists);
                    }
                    else
                    {
                        Assert.IsTrue(error == ErrorCode.Success);
                        accessor.Dispose();
                    }
                }

                node.IsReady = true;
            }
        }

        class GenContext
        {
            private readonly List<GenNode> m_AllNodes = new();
            private int m_Index;

            private static int GetObjectID(Random random, HashSet<int> ids)
            {
                while (true)
                {
                    int id = random.Next(1001);

                    if (ids.Add(id))
                    {
                        return id;
                    }
                }
            }

            public void GenerateContent(int filesToGo = 16384)
            {
                Queue<GenDirNode> nodesToGenerate = new();
                int generatedFiles = 0;
                Random random = new();

                nodesToGenerate.Enqueue(new GenDirNode(null, ""));
                m_AllNodes.Add(nodesToGenerate.Peek());

                while (nodesToGenerate.Any())
                {
                    GenDirNode current = nodesToGenerate.Dequeue();

                    int files = random.Next(2, 10);
                    int dirs = random.Next(1, 4);
                    HashSet<int> existingIDs = new();

                    for (int index = 0; index < files; ++index)
                    {
                        GenFileNode file = new(current, GetObjectID(random, existingIDs).ToString());

                        current.Children.Add(file);
                        generatedFiles++;

                        m_AllNodes.Add(file);
                    }

                    for (int index = 0; index < dirs; ++index)
                    {
                        GenDirNode dir = new(current, GetObjectID(random, existingIDs).ToString());

                        current.Children.Add(dir);

                        m_AllNodes.Add(dir);
                        nodesToGenerate.Enqueue(dir);
                    }

                    if (filesToGo < generatedFiles)
                    {
                        break;
                    }
                }
            }

            internal bool TryGetNext([NotNullWhen(true)] out GenNode? node)
            {
                lock (m_AllNodes)
                {
                    if (m_Index >= m_AllNodes.Count)
                    {
                        node = null;

                        return false;
                    }

                    node = m_AllNodes[m_Index++];

                    return true;
                }
            }
        }

        class GenNode
        {
            public GenNode(GenDirNode? parent, string name)
            {
                Name = name;
                Parent = parent;
            }

            private readonly object m_LockObject = new();

            public bool IsReady
            {
                get
                {
                    lock (m_LockObject)
                    {
                        return m_Processed;
                    }
                }
                set
                {
                    lock (m_LockObject)
                    {
                        m_Processed = value;
                    }
                }
            }

            private bool m_Processed;

            public string Name { get; init; }

            public GenDirNode? Parent { get; init; }
            public string Path => (Name.Length == 0) ? string.Empty : $"{(Parent?.Path ?? string.Empty)}/{Name}";
        }
        class GenDirNode: GenNode
        {
            public List<GenNode> Children { get; private set; } = new List<GenNode>();

            public GenDirNode(GenDirNode? parent, string name):
                base(parent, name)
            {
            }
        }

        class GenFileNode: GenNode
        {
            public GenFileNode(GenDirNode parent, string name) :
                base(parent, name)
            {
            }
        }
    }
}