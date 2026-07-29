namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>An OPC UA server the MTP declares. <paramref name="ElementId"/> identifies the CAEX
/// element so an edited endpoint can be written back to the right one (spec §6.3).</summary>
public sealed record EndpointCandidate(string ElementName, string ElementId, string Url);
