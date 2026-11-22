using System.Windows.Input;

namespace Aml.Editor.Plugin.MtpControl.Commands;

/// <summary>
/// An <see cref="ICommand"/> for async work that disables itself while running, so a
/// double-click cannot start a second overlapping operation.
/// </summary>
public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<Task> _execute;
    private readonly Func<bool>? _canExecute;
    private readonly Action<Exception>? _onError;
    private bool _running;

    /// <summary>Creates a command over its delegates.</summary>
    /// <param name="execute">The async operation to run when invoked.</param>
    /// <param name="canExecute">Decides enablement. Null means enabled whenever idle.</param>
    /// <param name="onError">
    /// Receives any exception the operation throws. Without it the exception is left to reach the
    /// WPF <c>SynchronizationContext</c> unhandled, which takes the editor down — always pass one.
    /// </param>
    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null, Action<Exception>? onError = null)
    {
        _execute = execute;
        _canExecute = canExecute;
        _onError = onError;
    }

    /// <summary>Whether the command is currently enabled — never while it is already running.</summary>
    /// <param name="parameter">WPF's command parameter; unused, enablement comes from the delegate.</param>
    /// <returns>True when idle and the guard allows it.</returns>
    public bool CanExecute(object? parameter) => !_running && (_canExecute?.Invoke() ?? true);

    /// <summary>
    /// <c>async void</c> is required by <see cref="ICommand"/>'s signature. Without an
    /// <c>onError</c> handler, an exception here would reach the WPF
    /// <c>SynchronizationContext</c> unhandled and take down the whole AML Editor process, not
    /// just this panel (docs/known-gaps.md).
    /// </summary>
    /// <param name="parameter">WPF's command parameter; unused.</param>
    public async void Execute(object? parameter)
    {
        _running = true;
        RaiseCanExecuteChanged();
        try
        {
            await _execute();
        }
        catch (Exception ex) when (_onError is not null)
        {
            _onError(ex);
        }
        finally
        {
            _running = false;
            RaiseCanExecuteChanged();
        }
    }

    /// <inheritdoc />
    public event EventHandler? CanExecuteChanged;

    /// <summary>Tells WPF to re-query <see cref="CanExecute"/>.</summary>
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
