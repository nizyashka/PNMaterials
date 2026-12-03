using PNMaterialsClient.ViewModels;

namespace PNMaterialsClient.Views.Dialogs;

public sealed partial class PurchaseRequestCardContentDialog : ContentDialog
{
    public PurchaseRequestCardViewModel ViewModel { get; }
    public ICommand ExitCommand { get; }

    public PurchaseRequestCardContentDialog()
    {
        this.InitializeComponent();
        ViewModel = App.Services.GetRequiredService<PurchaseRequestCardViewModel>();
        ExitCommand = new RelayCommand(CloseCard);
    }

    private void CloseCard()
    {
        Hide();
        ViewModel.Cts.Cancel();
    }

    private void FindMaterial(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var command = ViewModel.AddItemCommand;

        if (command.CanExecute(null))
            command.Execute(null);
    }
}
