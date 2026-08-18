using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

internal static class FixtureLoader
{
    internal static string Path(string name) => System.IO.Path.Combine("Fixtures", name);

    internal static CAEXDocument Load(string name) => CAEXDocument.LoadFromFile(Path(name));

    /// <summary>The 5-service, 7-procedure module. The primary conformant fixture.</summary>
    internal static CAEXDocument DrillingModule() => Load("DrillingModule.aml");

    /// <summary>The minimal 1-service, 1-procedure conformant module.</summary>
    internal static CAEXDocument StampingModule() => Load("StampingModule.aml");
}
