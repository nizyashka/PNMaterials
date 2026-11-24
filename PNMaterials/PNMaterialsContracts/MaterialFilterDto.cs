namespace PNMaterialsContracts;

public class MaterialFilterDto
{
    public int? GroupId { get; set; } = null;
    public bool IncludeArchived { get; set; } = false;
    public string? MaterialName { get; set; } = null;
}
