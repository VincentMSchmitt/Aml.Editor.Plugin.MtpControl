namespace Aml.Editor.Plugin.MtpControl.Core.Containers;

/// <summary>
/// Checks a container locally before it is opened, so an unfit file is refused with a clear
/// reason rather than failing deeper in the extractor.
/// </summary>
public interface ILocalPreflightValidator
{
    /// <summary>Runs every local check and gathers the findings in one pass.</summary>
    /// <param name="containerPath">Full path to the MTP/AMLX container to inspect.</param>
    /// <returns>All findings; check <see cref="PreflightResult.HasBlockingErrors"/> before opening.</returns>
    PreflightResult Validate(string containerPath);
}
