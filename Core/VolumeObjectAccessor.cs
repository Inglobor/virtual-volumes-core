using System;

using WW.VV.Common.Paths;
using WW.VV.Content.Perforce.ContentServer;
using WW.VV.Content.Perforce.ContentServer.Sources.SubTreeAtChangelist;
using WW.VV.Core.APIs;

namespace WW.VV.Core
{
    /// <summary>
    /// Represents enumeration outcome for EA, without payload.
    /// </summary>
    public struct ExtendedAttributeEnumInfo
    {
        public ObjectName Name { get; set; }

        public IDbgEnumInfoSource? DbgObject { get; set; }

        public override string ToString()
        {
            return $"{Name}";
        }

        public string ToDbgDesc()
        {
            return $"{Name} ({DbgObject?.GetDescription()})";
        }
    }


    public class ExtendedAttributeEnumInfoNameComparer : IComparer<ExtendedAttributeEnumInfo>
    {
        public static readonly ExtendedAttributeEnumInfoNameComparer Default = new();

        public int Compare(ExtendedAttributeEnumInfo x, ExtendedAttributeEnumInfo y)
        {
            return string.Compare(x.Name.Name, y.Name.Name, StringComparison.InvariantCulture);
        }
    }

    public class SecurityDesciptor
    {
        /// <summary>posix permission flags, if defined.
        /// traditional 
        /// </summary>
        public PosixPermissions? PosixPermissions { get; set; }
        public ulong? UserID { get; set; }
        public ulong? GroupID { get; set; }
    }

    public static class SecurityAttributesExtensions
    {
        public static SecurityAttributes LoadFromDescriptor(SecurityDesciptor? security)
        {
            SecurityAttributes attribute = new();

            if (security == null)
            {
                return attribute;
            }

            if (security.PosixPermissions != null)
            {
                attribute.TraditionalPermissions = (security.PosixPermissions.Value | PosixPermissions.Valid);
            }

            if (security.UserID != null)
            {
                attribute.UserID = security.UserID.Value;
            }

            if (security.GroupID != null)
            {
                attribute.GroupID = security.GroupID.Value;
            }

            return attribute;
        }

        public static SecurityDesciptor? ToDescriptor(this SecurityAttributes attributes)
        {
            if ((attributes.TraditionalPermissions & PosixPermissions.Valid) == 0)
            {
                return null;
            }

            return new SecurityDesciptor() { PosixPermissions = attributes.TraditionalPermissions & ~PosixPermissions.Valid, UserID = attributes.UserID == 0 ? null : attributes.UserID, GroupID = attributes.GroupID == 0 ? null : attributes.GroupID };
        }
    }

    public enum ExtendedFileAttributes
    {
        None = 0,
        Executable = 0x1000000
    }

#warning this should live elsewhere, with other ext methods?
    public static class FileTypeFlagsExtensions2
    {
        public static FileAttributes GetAttributes(this FileTypeFlags self, bool readonlyByDefault)
        {
            FileAttributes attributes = 0;

            if (readonlyByDefault && (self.IsWriteable() == false))
            {
                attributes |= FileAttributes.ReadOnly;
            }

            if (self.IsExecutable())
            {
                attributes |= (FileAttributes) ExtendedFileAttributes.Executable;
            }

            if (attributes == 0)
            {
                attributes = FileAttributes.Normal;
            }

            return attributes;
        }

        public static PosixPermissions GetPosixPermissions(this FileTypeFlags self, bool readonlyByDefault)
        {
            PosixPermissions flags = PosixPermissions.AllRead | PosixPermissions.Valid;

            if ((readonlyByDefault == false) || self.IsWriteable())
            {
                flags |= PosixPermissions.AllWrite;
            }

            if (self.IsExecutable())
            {
                flags |= PosixPermissions.AllExec;
            }

            return flags;
        }
    }
}