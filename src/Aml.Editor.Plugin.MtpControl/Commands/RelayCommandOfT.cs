using System.Windows.Input;

namespace Aml.Editor.Plugin.MtpControl.Commands;

/// <summary>
/// An <see cref="ICommand"/> whose delegates take the binding's <c>CommandParameter</c>, cast to
/// <typeparamref name="T"/>. A null parameter reaches the delegate as <c>default</c>, which for a nullable
/// <typeparamref name="T"/> is null — the version menu's "Auto" entry relies on that.
/// </summary>
/// <typeparam name="T">The parameter type.</typeparam>
public sealed class RelayCommand<T> : ICommand
{
    private readonly Action<T?> _execute;
    private readonly Func<T?, bool>? _canExecute;

    /// <summary>Creates a command over its delegates.</summary>
    /// <param name="execute">Runs when the command is invoked.</param>
    /// <param name="canExecute">Decides enablement. Null means always enabled.</param>
    public RelayCommand(Action<T?> execute, Func<T?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    /// <summary>Whether the command is currently enabled for <paramref name="parameter"/>.</summary>
    /// <param name="parameter">WPF's command parameter.</param>
    /// <returns>True when there is no guard, or the guard allows it.</returns>
    public bool CanExecute(object? parameter) => _canExecute?.Invoke(Cast(parameter)) ?? true;

    /// <summary>Runs the command.</summary>
    /// <param name="parameter">WPF's command parameter.</param>
    public void Execute(object? parameter) => _execute(Cast(parameter));

    /// <inheritdoc />
    public event EventHandler? CanExecuteChanged;

    /// <summary>Tells WPF to re-query <see cref="CanExecute"/>.</summary>
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

    private static T? Cast(object? parameter) => parameter is T value ? value : default;
}
