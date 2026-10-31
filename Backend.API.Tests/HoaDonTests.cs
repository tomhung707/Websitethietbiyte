using Backend.API.Models;
using Backend.API.Services;
using Xunit;

namespace Backend.API.Tests
{
    public class HoaDonTests
    {
        [Theory]
        [InlineData("0300588569", "DoanhNghiep", "0300588569")]          // MST thật của Vinamilk
        [InlineData("0101248141", "DoanhNghiep", "0101248141")]          // MST thật của FPT
        [InlineData("0101248141-001", "DoanhNghiep", "0101248141-001")]  // chi nhánh 13 số
        [InlineData("0101248141001", "DoanhNghiep", "0101248141-001")]
        [InlineData("0101248142", "DoanhNghiep", null)]                  // sai chữ số kiểm tra
        [InlineData("0101248141-000", "DoanhNghiep", null)]
        [InlineData("012345678", "DoanhNghiep", null)]
        [InlineData("079203001234", "CaNhan", "079203001234")]           // số định danh 12 số, mã tỉnh 079
        [InlineData("999203001234", "CaNhan", null)]                     // mã tỉnh không tồn tại
        [InlineData("0101248141", "CaNhan", null)]                       // cá nhân không nhận MST doanh nghiệp
        [InlineData("0101248141", "HoKinhDoanh", "0101248141")]          // hộ kinh doanh có MST 10 số
        [InlineData("079203001234", "HoKinhDoanh", "079203001234")]      // hoặc số định danh của chủ hộ
        [InlineData("0101248142", "HoKinhDoanh", null)]
        [InlineData("079203001234", "DoanhNghiep", null)]                // doanh nghiệp không dùng số định danh
        public void ChuanHoaMaSoThue(string ma, string loai, string? ketQua) =>
            Assert.Equal(ketQua, HoaDonService.ChuanHoaMaSoThue(ma, loai));

        [Theory]
        [InlineData(0, "Không đồng")]
        [InlineData(15, "Mười lăm đồng")]
        [InlineData(21, "Hai mươi mốt đồng")]
        [InlineData(105, "Một trăm lẻ năm đồng")]
        [InlineData(350000, "Ba trăm năm mươi nghìn đồng")]
        [InlineData(1000005, "Một triệu không trăm lẻ năm đồng")]
        [InlineData(4071000, "Bốn triệu không trăm bảy mươi mốt nghìn đồng")]
        [InlineData(1234567890, "Một tỷ hai trăm ba mươi tư triệu năm trăm sáu mươi bảy nghìn tám trăm chín mươi đồng")]
        public void DocSoTien(long so, string chu) => Assert.Equal(chu, HoaDonService.DocSoTien(so));

        [Theory]
        [InlineData("ketoan@fpt.com.vn", true)]
        [InlineData("a@b", false)]
        [InlineData("a b@c.vn", false)]
        [InlineData("khong-co-a-cong.vn", false)]
        public void EmailHopLe(string email, bool hopLe) => Assert.Equal(hopLe, HoaDonService.EmailHopLe(email));

        [Fact]
        public void TinhDong_TongChuaThueCongThue_KhopTienKhachTra()
        {
            var o = new Order { SoTienGiam = 104900, TongTien = 2 * 500000 + 49000 - 104900 + 30000 };
            o.OrderDetails.Add(new OrderDetail { ProductId = 1, SoLuong = 2, DonGia = 500000 });
            o.OrderDetails.Add(new OrderDetail { ProductId = 2, SoLuong = 1, DonGia = 49000 });

            var (dong, theoThue) = HoaDonService.TinhDong(o);

            Assert.Equal(4, dong.Count); // 2 sản phẩm + chiết khấu + phí vận chuyển
            Assert.Equal(o.TongTien, theoThue.Sum(t => t.TienChuaThue + t.TienThue));
            Assert.Equal(new[] { 5, 8 }, theoThue.Select(t => t.ThueSuat));
            Assert.True(dong[2].ThanhTien < 0);
            Assert.Equal(27778, dong[3].ThanhTien); // 30.000 gồm 8% thuế
        }
    }
}
