using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using System.Data.Entity;
using NikeStore.Models;
using NikeStore.Infrastructure;
namespace NikeStore.Controllers.Customer
{
    public class CheckoutController : Controller
    {
        public NikeStoreDBEntities data = new NikeStoreDBEntities();
        // Hiển thị trang thanh toán
        public ActionResult Index()
        {
            var gioHang = Session["GioHang"] as Dictionary<int, int>;
            if (gioHang == null || gioHang.Count == 0)
            {
                return RedirectToAction("Index", "Cart");
            }
            var danhSachId = gioHang.Keys.ToList();
            // Lấy thông tin sản phẩm và size
            var danhSachSanPham = data.product_variants
                .Include("product")
                .Include("size")
                .Where(v => danhSachId.Contains(v.variant_id))
                .ToList();
            // Lấy thông tin màu sắc
            var danhSachMauId = danhSachSanPham
                .Select(v => v.product_color_id)
                .Distinct()
                .ToList();
            // Lấy ảnh sản phẩm
            ViewBag.DanhSachAnh = data.product_images
                .Where(a => danhSachMauId.Contains(a.product_color_id) && a.image_angle == "Side")
                .ToList();
            ViewBag.GioHang = gioHang;
            ViewBag.DanhSachMau = data.product_colors
                .Include("color")
                .Where(m => danhSachMauId.Contains(m.product_color_id))
                .ToList();
            // Tính tổng tiền
            decimal tongTien = 0;
            foreach (var item in danhSachSanPham)
            {
                tongTien += item.product.price * gioHang[item.variant_id];
            }
            ViewBag.TongTien = tongTien;
            Session["CartCount"] = gioHang.Values.Sum();
            return View("~/Views/Customer/Checkout.cshtml", danhSachSanPham);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ApplyCoupon(string couponCode)
        {
            var gioHang = Session["GioHang"] as Dictionary<int, int>;
            if (gioHang == null || gioHang.Count == 0)
            {
                return Json(new { success = false, message = "Your cart is empty." });
            }

            var danhSachId = gioHang.Keys.ToList();

            // Lấy sản phẩm từ cơ sở dữ liệu
            var danhSachSanPham = data.product_variants
                .Include("product")
                .Where(v => danhSachId.Contains(v.variant_id))
                .ToList();
            if (danhSachSanPham.Count != gioHang.Count ||
                danhSachSanPham.Any(v => v.is_active != true || v.product.is_active != true || gioHang[v.variant_id] <= 0))
            {
                return Json(new { success = false, message = "Some products are no longer available." });
            }

            // Tính lại tổng tiền từ giỏ hàng
            decimal tongTien = danhSachSanPham.Sum(v => v.product.price * gioHang[v.variant_id]);

            coupon maGiamGia;
            decimal giamGia;
            string thongBao;
            bool hopLe = CouponService.TryApply(data, couponCode, tongTien, out maGiamGia, out giamGia, out thongBao);
            if (!hopLe)
            {
                return Json(new
                {
                    success = false,
                    message = thongBao,
                    subtotal = tongTien,
                    discount = 0,
                    total = tongTien
                });
            }

            return Json(new
            {
                success = true,
                message = thongBao,
                code = maGiamGia.code,
                subtotal = tongTien,
                discount = giamGia,
                total = tongTien - giamGia
            });
        }
    }

}