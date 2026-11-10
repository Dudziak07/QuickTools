using System.Threading.Tasks;
using QuickTools.Desktop.Common;
using Xunit;

namespace QuickTools.Desktop.Tests;

public class CommandAndObservableTests
{
    private class TestObservable : ObservableObject
    {
        private string _name = string.Empty;
        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value);
        }
    }

    [Fact]
    public void ObservableObject_SetProperty_FiresPropertyChangedEvent()
    {
        var obj = new TestObservable();
        string? changedProperty = null;
        obj.PropertyChanged += (_, e) => changedProperty = e.PropertyName;

        obj.Name = "NewValue";

        Assert.Equal("NewValue", obj.Name);
        Assert.Equal("Name", changedProperty);
    }

    [Fact]
    public void ObservableObject_SetProperty_SameValue_DoesNotFireEvent()
    {
        var obj = new TestObservable { Name = "Same" };
        bool eventFired = false;
        obj.PropertyChanged += (_, _) => eventFired = true;

        obj.Name = "Same";

        Assert.False(eventFired);
    }

    [Fact]
    public void RelayCommand_ExecutesAndRespectsCanExecute()
    {
        bool executed = false;
        bool canExecute = true;

        var cmd = new RelayCommand(() => executed = true, () => canExecute);

        Assert.True(cmd.CanExecute(null));
        cmd.Execute(null);
        Assert.True(executed);

        canExecute = false;
        Assert.False(cmd.CanExecute(null));
    }

    [Fact]
    public async Task AsyncRelayCommand_ExecutesAndTracksIsExecuting()
    {
        var tcs = new TaskCompletionSource<bool>();
        bool executed = false;

        var cmd = new AsyncRelayCommand(async () =>
        {
            executed = true;
            await tcs.Task;
        });

        Assert.False(cmd.IsExecuting);
        Assert.True(cmd.CanExecute(null));

        var task = cmd.ExecuteAsync();
        Assert.True(cmd.IsExecuting);
        Assert.False(cmd.CanExecute(null)); // Cannot execute while running

        tcs.SetResult(true);
        await task;

        Assert.False(cmd.IsExecuting);
        Assert.True(cmd.CanExecute(null));
        Assert.True(executed);
    }
}
