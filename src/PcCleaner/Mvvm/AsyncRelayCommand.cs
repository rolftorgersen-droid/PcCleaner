using System.Windows.Input;
using PcCleaner.Core;
using PcCleaner.Dialogs;

namespace PcCleaner.Mvvm;

/// <summary>
/// Kommando som kör asynkront arbete. Det är spärrat medan det körs, så att
/// en knapp inte kan startas två gånger, och fel visas i en dialog i stället
/// för att krascha programmet.
/// </summary>
public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<Task> _execute;
    private readonly Func<bool>? _canExecute;
    private bool _isRunning;

    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => !_isRunning && (_canExecute?.Invoke() ?? true);

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
        {
            return;
        }

        _isRunning = true;
        CommandManager.InvalidateRequerySuggested();
        try
        {
            await _execute();
        }
        catch (Exception ex)
        {
            Log.Error("Fel i kommando", ex);
            Dialog.Show(L.T("Något gick fel", "Something went wrong"), ex.Message, DialogKind.Error);
        }
        finally
        {
            _isRunning = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }
}
