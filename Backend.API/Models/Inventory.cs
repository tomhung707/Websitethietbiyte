using System.ComponentModel.DataAnnotations.Schema;
namespace Backend.API.Models;
// Tồn kho của một sản phẩm tại một chi nhánh (mỗi cặp ProductId + ChiNhanhId chỉ có một dòng)
[Table("Inventory")]
public class Inventory
{
    public int InventoryId { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int ChiNhanhId { get; set; } = 1;
    public ChiNhanh ChiNhanh { get; set; } = null!;
    public int SoLuongTon { get; set; }
    public int SoLuongToiThieu { get; set; } = 5;
    public DateTime NgayCapNhat { get; set; } = DateTime.Now;
}
