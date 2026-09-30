namespace Backend.API.Models;

public class UserAddress
{
    public int UserAddressId { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    
    public string SDT { get; set; } = null!;
    public string SoNhaTenDuong { get; set; } = null!;
    public int TinhId { get; set; }
    public Tinh Tinh { get; set; } = null!;
    public int PhuongXaId { get; set; }
    public PhuongXa PhuongXa { get; set; } = null!;
    
    public bool IsDefault { get; set; }
}
