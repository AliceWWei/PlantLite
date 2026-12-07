using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace PlantLite.App.ViewModels;

/// <summary>Minimal INotifyPropertyChanged base, to keep the app free of MVVM framework dependencies.</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class RelayCommand(Action execute, Func<bool>? canExecute = null) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => execute();
}

/// <summary>File pickers and message boxes, behind an interface so the view model has no UI code.</summary>
public interface IUserDialogs
{
    string? PickPlantFile();

    string? PickCsvSaveFile(string suggestedName);

    void ShowError(string title, string message);
}
