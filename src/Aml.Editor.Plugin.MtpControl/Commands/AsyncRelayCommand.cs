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

    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null, Action<Exception>? onError = null)
    {
        _execute = execute;
        _canExecute = canExecute;
        _onError = onError;
    }

    public bool CanExecute(object? parameter) => !_running && (_canExecute?.Invoke() ?? true);

    /// <summary>
    /// <c>async void</c> is required by <see cref="ICommand"/>'s signature. Without
    /// <paramref name="_onError"/>, an exception here would reach the WPF
    /// <c>SynchronizationContext</c> unhandled and take down the whole AML Editor process, not
    /// just this panel (docs/KNOWN_GAPS.md).
    /// </summary>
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

    public event EventHandler? CanExecuteChanged;

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
