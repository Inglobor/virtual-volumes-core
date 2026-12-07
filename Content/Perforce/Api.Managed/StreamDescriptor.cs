using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WW.Common;
using WW.Common.PathExpressions;
using WW.VV.Content.Perforce.Common;

namespace WW.VV.Content.Perforce.Api.Managed
{
    public enum StreamMappingSematicsType
    {
        Share,
        Isolate,
        Exclude,
        Include,
        Unknown,
        Redirect,
        RemappingSource,
        RemappingTarget,
        DirectoryRemappingSource,
        DirectoryRemappingTarget,
        Ignore,
        None,
    }

    public class PerforceStreamMappingSematics : IPatternSemantics<PerforceStreamMappingNodeSematics>
    {
        public static readonly PerforceStreamMappingSematics Share = new(StreamMappingSematicsType.Share);
        public static readonly PerforceStreamMappingSematics Exclude = new(StreamMappingSematicsType.Exclude);
        public static readonly PerforceStreamMappingSematics Isolate = new(StreamMappingSematicsType.Isolate);
        public static readonly PerforceStreamMappingSematics ImportPlus = new(StreamMappingSematicsType.Unknown);

        //public string? Source { get; init; }
        public string? RedirectTargetPath { get; init; }


        public string? AuxSematicsPath { get; init; }

        public PerforceStreamMappingSematics(StreamMappingSematicsType type)
        {
            Type = type;
        }

        public PerforceStreamMappingSematics(StreamMappingSematicsType type, string path)
        {
            Type = type;
            AuxSematicsPath = path;
        }

        private PerforceStreamMappingSematics(string target)
        {
            Type = StreamMappingSematicsType.Redirect;

            RedirectTargetPath = target;
        }

        // TODO: This should use its own type, not path one as this needs broader semantics
        public StreamMappingSematicsType Type { get; }

        public PerforceStreamMappingNodeSematics? ApplyOn(PerforceStreamMappingNodeSematics? baseSemantics, List<PxPatternElementBase> remainingElements, out bool result)
        {
            if (baseSemantics == null)
            {
                switch (Type)
                {
                    case StreamMappingSematicsType.RemappingSource:
                        {
                            if ((remainingElements.Count != 1) || (remainingElements[0] is not PxPatternAnythingElement))
                            {
                                result = false;

                                return null;
                            }

                            result = true;

                            return new PerforceStreamMappingNodeSematics(StreamMappingSematicsType.DirectoryRemappingSource);
                        }
                    case StreamMappingSematicsType.RemappingTarget:
                        {
                            if ((remainingElements.Count != 1) || (remainingElements[0] is not PxPatternAnythingElement))
                            {
                                result = false;

                                return null;
                            }

                            var pathPattern = PxPattern<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics>.Parse(AuxSematicsPath, '/', "...");

                            if ((pathPattern == null) || ((pathPattern.Elements.Count > 0) && (pathPattern.Elements.Last() is not PxPatternAnythingElement)))
                            {
                                result = false;

                                return null;
                            }

                            string effectiveSourceSuffix = ((pathPattern == null) || (pathPattern.Elements.Count <= 1)) ? string.Empty : string.Join("/", pathPattern.Elements.GetRange(0, pathPattern.Elements.Count - 1).Select(e => (e as PxPatternNameElement).Name));

                            result = true;

                            var semantics = new PerforceStreamMappingNodeSematics(StreamMappingSematicsType.DirectoryRemappingTarget);

                            semantics.SetBasePath(effectiveSourceSuffix);

                            return semantics;
                        }
                    case StreamMappingSematicsType.Ignore:
                        {
                            result = true;

                            var semantics = new PerforceStreamMappingNodeSematics(StreamMappingSematicsType.Ignore);

                            semantics.SetIgnorePattern(this.AuxSematicsPath!);

                            return semantics;
                        }

                    case StreamMappingSematicsType.Include:
                        {
                            result = true;

                            var semantics = new PerforceStreamMappingNodeSematics(StreamMappingSematicsType.Include);

                            semantics.SetBasePath(this.AuxSematicsPath!);

                            return semantics;
                        }

                    default:
                        break;
                }

                result = true;

                return new PerforceStreamMappingNodeSematics(Type);
            }

            PerforceStreamMappingNodeSematics targetSemantics = baseSemantics;

            if (Type == StreamMappingSematicsType.Redirect)
            {
                targetSemantics.AddRedirect(this);
                result = true;

                return targetSemantics;
            }

            if (targetSemantics.Type == StreamMappingSematicsType.None)
            {
                targetSemantics.Type = Type;
                result = true;

                return targetSemantics;
            }

            if (targetSemantics.Type == this.Type)
            {
                // TODO: Maybe not always "just like that"
                result = true;

                return targetSemantics;
            }

            throw new NotImplementedException();
        }

        /// <summary>
        /// Creates semantics defining a redirection of path from path represented by the node to given target (e.g. source virtual stream to target physical stream).
        /// </summary>
        public static PerforceStreamMappingSematics CreateRedirect(string targetPath)
        {
            return new PerforceStreamMappingSematics(targetPath);
        }

        public static StreamMappingSematicsType TranslateType(StreamPathEntryType type)
        {
            switch (type)
            {
                case StreamPathEntryType.Share:
                    return StreamMappingSematicsType.Share;
                case StreamPathEntryType.Isolate:
                    return StreamMappingSematicsType.Isolate;
                case StreamPathEntryType.Exclude:
                    return StreamMappingSematicsType.Exclude;
                case StreamPathEntryType.Include:
                    return StreamMappingSematicsType.Include;
                case StreamPathEntryType.Unknown:
                    return StreamMappingSematicsType.Unknown;
                case StreamPathEntryType.Redirect:
                    return StreamMappingSematicsType.Redirect;
                case StreamPathEntryType.None:
                    return StreamMappingSematicsType.None;
                default:
                    return StreamMappingSematicsType.Unknown;
            }
        }
    }

    public class PerforceStreamMappingNodeSematics : INodeSemantics
    {
        public StreamMappingSematicsType Type { get; set; }

        /// <summary>
        /// Simple-case construction; no extended information, inherited info... TODO.. 
        /// </summary>
        public PerforceStreamMappingNodeSematics(StreamMappingSematicsType type = StreamMappingSematicsType.None)
        {
            this.Type = type;
        }

        /// <summary>
        /// Determines whether given path is _included_ in this node.
        /// </summary>
        /// <param name="path">Path to be checked.</param>
        /// <param name="pathOffset">Offset within the path pertaining to current node (= logical depth of this node).</param>
        internal StreamContentInclusionMode IsIncluded(List<string> path, PathExpressionNode<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics> owningNode)
        {
            // TODO: The content should be more complex here..
            switch (this.Type)
            {
                case StreamMappingSematicsType.Exclude:
                    return StreamContentInclusionMode.Excluded;

                case StreamMappingSematicsType.Isolate:
                case StreamMappingSematicsType.Share:
                case StreamMappingSematicsType.Unknown:
                default:
                    return StreamContentInclusionMode.Included;
            }
        }

        internal void AddRedirect(PerforceStreamMappingSematics sematics)
        {
            m_BasePathRedirect = sematics.RedirectTargetPath;
        }

        /// <summary>
        /// Explicit base path this node represents, if any.
        /// </summary>
        private string? m_BasePath;

        /// <summary>
        /// Redirect for the base path pertaining to this node, if any. Note that this path _can_ be defined although explicit `m_BasePath` is not.
        /// </summary>
        private string? m_BasePathRedirect;

        /// <summary>
        /// Set base path this node represents. Note that this path may be relative for certain sematics (remapping).
        /// </summary>
        public void SetBasePath(string basePath)
        {
            this.m_BasePath = basePath;
        }

        private string? m_IgnorePattern;
        /// <summary>
        /// Set base path this node represents. Note that this path may be relative for certain sematics (remapping).
        /// </summary>
        public void SetIgnorePattern(string pattern)
        {
            // TODO: Use structured data from above already..
            this.m_IgnorePattern = pattern;
        }

        public string? IgnorePattern => m_IgnorePattern;

        public string? GetPath()
        {
            if (m_BasePathRedirect != null)
            {
                return m_BasePathRedirect;
            }

            if (m_BasePath != null)
            {
                return m_BasePath;
            }

            return null;
        }


        public string? GetPhysicalPathForLogicalPath(PathExpressionNode<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics> node, string logicalPath)
        {
            List<string>? path = ParsePath(logicalPath, '/');

            if (path == null)
            {
                if (m_BasePathRedirect != null)
                {
                    return m_BasePathRedirect;
                }

                return m_BasePath;
            }

            return GetPhysicalPathForLogicalPath2(node, path, 0, out bool resolved);
        }

        private string? GetPhysicalPathForLogicalPath2(PathExpressionNode<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics> node, List<string> path, int index, out bool resolved)
        {
            if (index >= path.Count)
            {
                // No more sub-elements, need to resolve here or abort
                if ((m_BasePath != null) || (m_BasePathRedirect != null))
                {
                    resolved = true;

                    // Base path is set for this node -> replaces lookup path completely.
                    return (m_BasePathRedirect ?? m_BasePath);
                }

                resolved = false;

                return null;
            }

            // Try to go down
            string label = path[index];

            if (node.TryGetChildByName(label, out PathExpressionNode<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics>? subNode) == true)
            {
                string? result = subNode!.Semantics.GetPhysicalPathForLogicalPath2(subNode, path, index + 1, out bool subResolved);

                if (subResolved)
                {
                    resolved = subResolved;

                    return result;
                }
            }

            // Path was not resolved in sub-node, try resolving here.
            if (m_BasePathRedirect != null)
            {
                resolved = true;

                return (m_BasePathRedirect + "/" + string.Join('/', path.Skip(index)));
            }

            if (m_BasePath != null)
            {
                resolved = true;

                return (m_BasePath + "/" + string.Join('/', path.Skip(index)));
            }

            resolved = false;

            return null;
        }

        public static List<string>? ParsePath(string pattern, char separator)
        {
            string[] elements = pattern.Split(new char[] { separator }, StringSplitOptions.RemoveEmptyEntries);

            if (elements.Length == 0)
            {
                return null;
            }

            return elements.ToList();
        }

        public override string ToString()
        {
            if (m_BasePathRedirect == null)
            {
                if (m_BasePath == null)
                {
                    return $"{Type}";
                }
                else
                {
                    return $"{Type}: '{m_BasePath}'";
                }
            }
            else
            {
                return $"{Type}: '{m_BasePath}' -> '{m_BasePathRedirect}'";
            }
        }

        public bool HasInclusiveSemantics()
        {
            switch (this.Type)
            {
                case StreamMappingSematicsType.Exclude:
                    return false;

                case StreamMappingSematicsType.Isolate:
                case StreamMappingSematicsType.Share:
                case StreamMappingSematicsType.Unknown:
                default:
                    return true;
            }
        }
    }

    public class PerforceExpressionNode: PathExpressionNode<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics>
    {
    }

    public enum StreamContentInclusionMode
    {
        Undefined,
        Included,
        Excluded
    }

}
