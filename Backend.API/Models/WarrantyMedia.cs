namespace Backend.API.Models;

public static class WarrantyMediaType
{
    public const string Image = "Image";
    public const string Video = "Video";
}

public class WarrantyMedia
{
    public int MediaId { get; set; }
    
    public int RequestId { get; set; }
    public WarrantyRequest WarrantyRequest { get; set; } = null!;
    
    public string FilePath { get; set; } = null!;
    public string MediaType { get; set; } = WarrantyMediaType.Image;
    
    public DateTime NgayTao { get; set; } = DateTime.Now;
}
