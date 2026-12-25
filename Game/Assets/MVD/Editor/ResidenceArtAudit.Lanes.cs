// Temporary (not committed): one export entry per repair lane so that parallel lanes do not overwrite each other's output.
public static partial class ResidenceArtAudit
{
    public static void RunL1() => ExportTo("ArtAudit-L1");
    public static void RunL2() => ExportTo("ArtAudit-L2");
    public static void RunL3() => ExportTo("ArtAudit-L3");
    public static void RunL4() => ExportTo("ArtAudit-L4");
    public static void RunL5() => ExportTo("ArtAudit-L5");
    public static void RunL6() => ExportTo("ArtAudit-L6");
    public static void RunL7() => ExportTo("ArtAudit-L7");
    public static void RunL8() => ExportTo("ArtAudit-L8");
}
