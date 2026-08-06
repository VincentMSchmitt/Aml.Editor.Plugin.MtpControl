namespace Aml.Editor.Plugin.MtpControl.Core.Containers;

public interface ILocalPreflightValidator
{
    PreflightResult Validate(string containerPath);
}
