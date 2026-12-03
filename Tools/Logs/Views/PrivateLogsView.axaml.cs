using System.Threading.Tasks;
using Avalonia.Controls;
using CityHelper.Tools.Logs.ViewModels;

namespace CityHelper.Tools.Logs.Views;

public partial class PrivateLogsView : UserControl
{
    public PrivateLogsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PrivateLogsViewModel vm)
                vm.Confirm = ConfirmAsync;
        };
    }

    private async Task<bool> ConfirmAsync(string message) =>
        TopLevel.GetTopLevel(this) is Window owner && await new CityHelper.Views.ConfirmBox("Remove AFK Messages", message).ShowDialog<bool>(owner);
}
