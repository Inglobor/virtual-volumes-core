using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mime;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace WW.VV.Layers.Static
{
    /// <summary>
    /// Implements configuration for read-only layer providing static content.
    /// </summary>
    public class Configuration : Common.Configuration.LayerBase, IEquatable<Configuration>
    {
        public DirectoryCfgNode? Content { get; set; }

        /// <summary>
        /// Constructor.
        /// </summary>
        /// <param name="name">Name of the layer.</param>
        /// <param name="mountPath">Location of the layer root within the volume.</param>
        public Configuration(string name, string? mountPath) :
            base(name, mountPath)
        {
        }
        protected override Common.Configuration.LayerBase CreateCloneInstance()
        {
            return new Configuration(Name, LogicalPath);
        }
        protected override void FillCloneInstance(Common.Configuration.LayerBase clone)
        {
            if (clone is not Configuration typed)
            {
                throw new InvalidOperationException();
            }

            FillCloneInstance(typed);
        }
        protected void FillCloneInstance(Configuration clone)
        {
            clone.Content = (Content?.Clone() as DirectoryCfgNode)!;

            base.FillCloneInstance(clone);
        }
        public static Configuration Dbg_CreateConfig1()
        {
            Configuration instance = new("cfg1", "/a/b")
            {
                Content = new DirectoryCfgNode()
                {
                    Name = "",
                    ID = 1,
                    Children = new List<ObjectCfgNode>()
                    {
                        new FileCfgNode()
                        {
                            Name = "c",
                            ID = 2,
                            ContentLength = 10,
                            ContentType = FileContentType.Incremental
                        },
                        new DirectoryCfgNode()
                        {
                            Name = "places",
                            ID = 3,
                            Children = new List<ObjectCfgNode>()
                            {
                                new FileCfgNode()
                                {
                                    Name = "Ost Guruth",
                                    ID = 4,
                                    ContentType = FileContentType.Incremental,
                                    ContentLength = 5,
                                },
                                new FileCfgNode()
                                {
                                    Name = "Osgiliath",
                                    ID = 5,
                                    ContentType = FileContentType.Incremental,
                                    ContentLength = 50,
                                }
                            }
                        }
                    }
                }
            };

            return instance;
        }
        public override bool Equals(object? obj)
        {
            return Equals(obj as Configuration);
        }
        public bool Equals(Configuration? other)
        {
            if (other == null)
            {
                return false;
            }

            if (string.Equals(LogicalPath, other.LogicalPath) == false)
            {
                return false;
            }

            if (Content != null)
            {
                if (Content.Equals(other.Content) == false)
                {
                    return false;
                }
            }
            else if (other.Content != null)
            {
                return false;
            }

            return true;
        }
        public override int GetHashCode()
        {
            return (LogicalPath?.GetHashCode() ?? 0) + (Name?.GetHashCode() ?? 0) + (Content?.GetHashCode() ?? 0);
        }
    }

    public enum FileContentType
    {
        Default,
        Random,
        Incremental,
        External,
    }

    public class FileCfgNode : ObjectCfgNode, IEquatable<FileCfgNode>
    {
        public FileContentType ContentType { get; set; }
        public ulong ContentLength { get; set; }
        public string? ExternalContentPath { get; set; }
        public bool IsDeleted { get; set; }

        internal override ObjectCfgNode Clone()
        {
            return new FileCfgNode()
            {
                ContentLength = ContentLength,
                ContentType = ContentType,
                Name = Name,
                ExternalContentPath = ExternalContentPath,
                ID = ID
            };
        }
        public override bool Equals(object? obj)
        {
            return Equals(obj as FileCfgNode);
        }
        public override int GetHashCode()
        {
            return (Name?.GetHashCode() ?? 0) + ContentLength.GetHashCode() + ContentType.GetHashCode() + IsDeleted.GetHashCode() + (ExternalContentPath?.GetHashCode() ?? 0);
        }

        public bool Equals(FileCfgNode? other)
        {
            if (other == null)
            {
                return false;
            }

            if (ID != other.ID)
            {
                return false;
            }

            if (string.Equals(Name, other.Name) == false)
            {
                return false;
            }

            if (string.Equals(ExternalContentPath, other.ExternalContentPath) == false)
            {
                return false;
            }

            if (ContentLength != other.ContentLength)
            {
                return false;
            }

            if (ContentType != other.ContentType)
            {
                return false;
            }

            if (IsDeleted != other.IsDeleted)
            {
                return false;
            }

            return true;
        }
    }

    public abstract class ObjectCfgNode
    {
        public string? Name { get; set; }

        /// <summary>
        /// Numerical ID of the object. This ID has to be provided unique.
        /// </summary>
        public uint ID { get; set; }

        internal abstract ObjectCfgNode Clone();
    }

    public class DirectoryCfgNode : ObjectCfgNode, IEquatable<DirectoryCfgNode>
    {
        public List<ObjectCfgNode>? Children { get; set; }

        public bool Equals(DirectoryCfgNode? other)
        {
            if (other == null)
            {
                return false;
            }

            if (string.Equals(Name, other.Name) == false)
            {
                return false;
            }

            if (Children != null)
            {
                if (other.Children == null)
                {
                    return false;
                }

                if (Children.Count != other.Children.Count)
                {
                    return false;
                }

                for (int childIndex = 0; childIndex < Children.Count; ++childIndex)
                {
                    if (Children[childIndex].Equals(other.Children[childIndex]) == false)
                    {
                        return false;
                    }
                }
            }
            else if (other.Children != null)
            {
                return false;
            }

            return true;
        }
        public override bool Equals(object? obj)
        {
            return Equals(obj as DirectoryCfgNode);
        }
        public override int GetHashCode()
        {
            return (Name?.GetHashCode() ?? 0) + (Children?.Sum(c => c.GetHashCode()) ?? 0);
        }

        internal override ObjectCfgNode Clone()
        {
            return new DirectoryCfgNode()
            {
                Children = Children?.Select(child => child.Clone()).ToList(),
                Name = Name,
                ID = ID
            };
        }
    }

    public class LayerConfigurationBuilder
    {
        public LayerConfigurationBuilder WithFile()
        {
            //Name = "a",
            //                ID = 2,
            //                ContentType = WW.VV.Layers.Static.FileContentType.External,
            //                ExternalContentPath = tag.TestPayloadBaseFile,

            return this;
        }
    }

    public class DirConfigurationBuilder
    {
        public string? Name { get; private set; }
        public uint? ID { get; private set; }

        public DirConfigurationBuilder WithSelf(string name, uint id)
        {
            Name = name;
            ID = id;

            return this;
        }

        private readonly List<ObjectCfgNode> m_Children = new();

        public DirConfigurationBuilder WithExternalFile(string name, uint id, string externalPath)
        {
            m_Children.Add(new FileCfgNode() { ID = id, Name = name, ContentType = FileContentType.External, ExternalContentPath = externalPath });

            return this;
        }
        public DirConfigurationBuilder WithIncrementalFile(string name, uint id, uint length)
        {
            m_Children.Add(new FileCfgNode() { ID = id, Name = name, ContentType = FileContentType.Incremental, ContentLength = length });

            return this;
        }

        public DirConfigurationBuilder WithDir(string name, uint id, IEnumerable<ObjectCfgNode> content)
        {
            return WithDir(new DirectoryCfgNode() { ID = id, Name = name, Children = content.ToList() });
        }

        public DirConfigurationBuilder WithDir(DirectoryCfgNode dir)
        {
            m_Children.Add(dir);

            return this;
        }

        public DirectoryCfgNode Construct()
        {
            if ((ID.HasValue == false) || (Name == null))
            {
                throw new InvalidOperationException();
            }

            return new() { ID = this.ID.Value, Name = Name, Children = m_Children };
        }
    }
}
