using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>
/// The <see cref="INotifyPropertyChanged"/> plumbing every view model here shares.
/// </summary>
public abstract class ViewModelBase : INotifyPropertyChanged
{
    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Assigns a backing field and raises a change notification if the value moved.</summary>
    /// <typeparam name="T">The property's type.</typeparam>
    /// <param name="field">The backing field, by reference.</param>
    /// <param name="value">The value to assign.</param>
    /// <param name="propertyName">The property's name; supplied by the compiler.</param>
    /// <returns>True when the value changed and a notification was raised.</returns>
    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }

    /// <summary>Raises a change notification unconditionally, for a computed property.</summary>
    /// <param name="propertyName">The property's name; supplied by the compiler.</param>
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
