namespace Aml.Editor.Plugin.MtpControl.Core.Containers;

public interface IMtpContainerReader
{
    MtpContext Read(string containerPath);

    /// <summary>Copies the container's manifest AML entry to a temp file and returns its path.</summary>
    string ExtractEmbeddedAml(string containerPath);

    /// <summary>True when <paramref name="path"/> is a bare .aml file rather than an MTP/AMLX zip container.</summary>
    bool IsBareAmlFile(string path);

    /// <summary>True when <paramref name="path"/> is an MTP container this plugin extracts and can
    /// repack. Deliberately not "is a zip": .amlx is also a zip, but the AML Editor opens and saves
    /// it natively, so interposing on it would replace a working round-trip with a temp copy the
    /// editor cannot write back.</summary>
    bool IsMtpContainer(string path);
}
