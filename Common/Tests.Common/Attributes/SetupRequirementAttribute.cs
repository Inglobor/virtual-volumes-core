using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WW.VV.Tests.Common.Attributes
{
    /// <summary>
    /// Represents requirement stated by a test case.
    /// </summary>
    [System.AttributeUsage(System.AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
    public sealed class SetupRequirementAttribute : Attribute
    {
        /// <summary>
        /// Constructs the requirement attribute given the identifier.
        /// </summary>
        /// <param name="requirementToken">Identifier of the requirement.</param>
        public SetupRequirementAttribute(string requirementToken)
        {
            RequirementToken = requirementToken;
        }

        /// <summary>
        /// Identifier of the requirement.
        /// </summary>
        public string RequirementToken { get; init; }

        /// <summary>
        /// Optional description of the token/usage.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// If set the requirement is inverse (= target asks for absence of the requirement).
        /// </summary>
        public bool Inverse { get; set; } = false;

        public override string ToString()
        {
            return (Inverse ? $"[NOT] {RequirementToken}" : RequirementToken);
        }
    }

    /// <summary>
    /// Represents a test case.
    /// </summary>
    [System.AttributeUsage(System.AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
    public sealed class TestCaseAttribute : Attribute
    {
        /// <summary>
        /// Constructs the attribute.
        /// </summary>
        public TestCaseAttribute()
        {
        }

        /// <summary>
        /// Optional description of the token/usage.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Optional label for the test case.
        /// </summary>
        public string? Label { get; set; }
    }

    /// <summary>
    /// Marks a test case as only appropriate for given OS.
    /// </summary>
    [System.AttributeUsage(System.AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
    public sealed class TestCaseEnvironmentAttribute : Attribute
    {
        /// <summary>
        /// Constructs the attribute.
        /// </summary>
        public TestCaseEnvironmentAttribute()
        {
        }

        /// <summary>
        /// Optional description.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// OS this usage enables.
        /// </summary>
        public TargetOS OS
        {
            get
            {
                return OSIfSet.GetValueOrDefault();
            }
            set
            {
                OSIfSet = value;
            }
        }

        /// <summary>
        /// OS this usage enables.
        /// </summary>
        public TargetOS? OSIfSet { get; set; }

        /// <summary>
        /// Io adapter this usage enables.
        /// </summary>
        public OsIoAdapter IoAdapter
        {
            get
            {
                return IoAdapterIfSet.GetValueOrDefault();
            }
            set
            {
                IoAdapterIfSet = value;
            }
        }

        /// <summary>
        /// Io adapter this usage enables.
        /// </summary>
        public OsIoAdapter? IoAdapterIfSet { get; set; } = null;
    }

    /// <summary>
    /// Represents a generated code.
    /// </summary>
    [System.AttributeUsage(System.AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
    public sealed class GeneratedAttribute : Attribute
    {
        /// <summary>
        /// Constructs the attribute.
        /// </summary>
        public GeneratedAttribute()
        {
        }

        /// <summary>
        /// Test-specific logical path.
        /// </summary>
        public string? LogicalPath { get; set; } = null;
    }

    public static class SetupRequirements
    {
        public static byte[] TestContent1 = GetTestContent1();

        private static byte[] GetTestContent1()
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                return Encoding.Default.GetBytes("One ring to rule them all,\r\n" +
                            "one ring to bind them,\r\n" +
                            "one ring to find them all,\r\n" +
                            "and in the darkness bind them!\r\n");
            }
            else
            {
                return Encoding.Default.GetBytes("One ring to rule them all,\n" +
                            "one ring to bind them,\n" +
                            "one ring to find them all,\n" +
                            "and in the darkness bind them!\n");
            }
        }

        public const string EmptyWorkspace = $"[{nameof(SetupRequirements)}] No content in the workspace";
        public const string WriteableWorkspace = $"[{nameof(SetupRequirements)}] Workspace can be written to";
        public const string NonWriteableWorkspace = $"[{nameof(SetupRequirements)}] Workspace cannot be written to";
        // TODO: Rename to "OSAPICompatible"
        public const string IsWinAPICompatible = $"[{nameof(SetupRequirements)}] Setup is compatible with Win OS API -> it is possible to run arbitrary applications in the context, such as xcopy.";

        public const string File_ABC = $"[{nameof(SetupRequirements)}] File: /a/b/c";
        public const string File_ABC_Textual = $"[{nameof(SetupRequirements)}] File: /a/b/c with textual content";
        public const string File_ABC_Readonly = $"[{nameof(SetupRequirements)}] File: /a/b/c (with read-only flag)";
        public const string File_ABC_TestContent1 = $"[{nameof(SetupRequirements)}] File: /a/b/c (with content matching {nameof(TestContent1)})";
        public const string Directory_AF = $"[{nameof(SetupRequirements)}] Directory: /a/f";
        public const string Object_ABD = $"[{nameof(SetupRequirements)}] Any object: /a/b/d";
        public const string Object_ACD = $"[{nameof(SetupRequirements)}] Any object: /a/c/d";
        public const string File_ABD = $"[{nameof(SetupRequirements)}] File: /a/b/d";
        public const string Dir_AB = $"[{nameof(SetupRequirements)}] Dir: /a/b";
        public const string Dir_AC = $"[{nameof(SetupRequirements)}] Dir: /a/c";
        public const string Content_ABX = $"[{nameof(SetupRequirements)}] Any content in: /a/b/*";
        public const string UnstableReadOnlyLayerObjectIDs = $"[{nameof(SetupRequirements)}] Object IDs on read-only layer content are not guaranteed to be stable.";
    }

    /// <summary>
    /// Represents a test setup.
    /// </summary>
    [System.AttributeUsage(System.AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
    public sealed class TestSetupAttribute : Attribute
    {
        /// <summary>
        /// Constructs the attribute.
        /// </summary>
        public TestSetupAttribute()
        {
        }

        /// <summary>
        /// Optional description of the setup.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Optional platfom tag for the test setup.
        /// </summary>
        public string? PlatformTag { get; set; }

        /// <summary>
        /// Optional platfom tag for the test setup.
        /// </summary>
        public ContentSource ContentPlatform { get; set; } = ContentSource.Unknown;

        /// <summary>
        /// OS architecture the test is compatible with.
        /// </summary>
        public TargetOS OS { get; set; } = TargetOS.Any;

        /// <summary>
        /// If set the setup is not subject to duplicate checking.
        /// </summary>
        public bool Unique { get; set; }
        public bool ExplicitTestsOnly { get; set; } = false;
    }

    /// <summary>
    /// Represents provision stated by a setup.
    /// </summary>
    [System.AttributeUsage(System.AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
    public sealed class SetupProvisionAttribute : Attribute
    {
        /// <summary>
        /// Constructs the provision attribute given the identifier.
        /// </summary>
        /// <param name="requirementToken">Identifier of the requirement.</param>
        public SetupProvisionAttribute(string requirementToken)
        {
            RequirementToken = requirementToken;
        }

        /// <summary>
        /// Identifier of the requirement.
        /// </summary>
        public string RequirementToken { get; init; }

        /// <summary>
        /// Optional description.
        /// </summary>
        public string? Description { get; set; }
    }

    /// <summary>
    /// Represents customization requirement stated by a test case.
    /// </summary>
    [System.AttributeUsage(System.AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
    public sealed class SetupCustomizationAttribute : Attribute
    {
        /// <summary>
        /// Constructs the requirement attribute given the type.
        /// </summary>
        /// <param name="type">Customization type to use for the test.</param>
        public SetupCustomizationAttribute(Type type)
        {
            Type = type;
        }

        /// <summary>
        /// Customization type.
        /// </summary>
        public Type Type { get; init; }
    }
    public class SetupCustomizationMetadata
    {
        public Type Type { get; init; }

        public SetupCustomizationMetadata(Type type)
        {
            Type = type;
        }

        public override string ToString()
        {
            return Type.FullName ?? "???";
        }
    }
}
