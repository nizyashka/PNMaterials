using PNMaterialsContracts;

namespace PNMaterialsClient.ViewModels;

public partial class RequestItemViewModel : ObservableObject
{
    [ObservableProperty]
    private int? _materialId;

    [ObservableProperty]
    public string _materialCode = string.Empty;

    [ObservableProperty]
    public string _materialName = string.Empty;

    [ObservableProperty]
    public string _unitName = string.Empty;

    [ObservableProperty]
    public bool _unitAllowsFractions = true;

    [ObservableProperty]
    private double _quantity = 1;

    [ObservableProperty]
    private string _positionText = string.Empty;

    [ObservableProperty]
    private bool _isEditMode;

    public IRelayCommand? RemoveCommand { get; set; }
}
