using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using NikeStore.Models;
using NikeStore.Infrastructure;

namespace NikeStore.Controllers.Customer
{
    public class OrderController : Controller
    {
        public NikeStoreDBEntities data = new NikeStoreDBEntities();

        // Xác nhận đặt hàng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PlaceOrder(string recipientName, string recipientPhone, string shippingAddress, string note, string paymentMethod, string couponCode)
        {
            var gioHang = Session["GioHang"] as Dictionary<int, int>;
            if (gioHang == null || gioHang.Count == 0)
            {
                return RedirectToAction("Index", "Cart");
            }

            // Kiểm tra thông tin giao hàng
            if (string.IsNullOrWhiteSpace(recipientName) ||
                string.IsNullOrWhiteSpace(recipientPhone) ||
                string.IsNullOrWhiteSpace(shippingAddress))
            {
                TempData["CouponError"] = "Please complete your delivery information.";
                return RedirectToAction("Index", "Checkout");
            }

            // Hiện tại trang Checkout chỉ hỗ trợ COD
            if (paymentMethod != "COD")
            {
                TempData["CouponError"] = "Invalid payment method.";
                return RedirectToAction("Index", "Checkout");
            }

            // Sử dụng Transaction để đảm bảo tính toàn vẹn dữ liệu
            using (var transaction = data.Database.BeginTransaction())
            {
                try
                {
                    var danhSachId = gioHang.Keys.ToList();

                    // Lấy sản phẩm từ cơ sở dữ liệu
                    var danhSachSanPham = data.product_variants
                        .Include("product")
                        .Include("size")
                        .Where(v => danhSachId.Contains(v.variant_id))
                        .ToList();

                    // Kiểm tra lại giỏ hàng
                    if (danhSachSanPham.Count != gioHang.Count ||
                        danhSachSanPham.Any(v => v.is_active != true || v.product.is_active != true || gioHang[v.variant_id] <= 0 || gioHang[v.variant_id] > (v.stock_quantity ?? 0)))
                    {
                        transaction.Rollback();
                        TempData["CouponError"] = "Some products are unavailable or have insufficient stock.";
                        return RedirectToAction("Index", "Checkout");
                    }

                    // Tính tổng tiền ban đầu
                    decimal tongTien = 0;
                    foreach (var item in danhSachSanPham)
                    {
                        tongTien += item.product.price * gioHang[item.variant_id];
                    }

                    decimal giamGia = 0;
                    decimal phiVanChuyen = 0;
                    coupon maGiamGia = null;

                    // Kiểm tra lại mã giảm giá tại Backend
                    if (!string.IsNullOrWhiteSpace(couponCode))
                    {
                        string thongBao;
                        bool hopLe = CouponService.TryApply(data, couponCode, tongTien, out maGiamGia, out giamGia, out thongBao, lockForUpdate: true);
                        if (!hopLe)
                        {
                            transaction.Rollback();
                            TempData["CouponError"] = thongBao;
                            return RedirectToAction("Index", "Checkout");
                        }
                    }

                    // Tính tổng tiền sau giảm giá
                    decimal tongThanhToan = tongTien - giamGia + phiVanChuyen;

                    // Tạo đơn hàng
                    order donHang = new order();
                    donHang.order_code = "NK" + DateTime.Now.ToString("yyyyMMddHHmmssfff");
                    donHang.customer_id = Session["UserID"] as int?;
                    donHang.order_date = DateTime.Now;
                    donHang.recipient_name = recipientName.Trim();
                    donHang.recipient_phone = recipientPhone.Trim();
                    donHang.shipping_address = shippingAddress.Trim();

                    // Lưu thông tin mã giảm giá
                    donHang.coupon_id = maGiamGia != null ? (int?)maGiamGia.coupon_id : null;
                    donHang.subtotal = tongTien;
                    donHang.discount_amount = giamGia;
                    donHang.shipping_fee = phiVanChuyen;
                    donHang.total_amount = tongThanhToan;
                    donHang.order_status = "Pending";
                    donHang.payment_method = paymentMethod;
                    donHang.payment_status = "Unpaid";
                    donHang.note = note;
                    donHang.updated_at = DateTime.Now;

                    data.orders.Add(donHang);
                    data.SaveChanges();

                    // Lưu chi tiết đơn hàng
                    foreach (var item in danhSachSanPham)
                    {
                        var mau = data.product_colors
                            .Include("color")
                            .FirstOrDefault(m => m.product_color_id == item.product_color_id);

                        order_details chiTiet = new order_details();
                        chiTiet.order_id = donHang.order_id;
                        chiTiet.variant_id = item.variant_id;
                        chiTiet.product_name = item.product.product_name;
                        chiTiet.size_value = item.size.size_value;
                        chiTiet.color_name = mau != null && mau.color != null ? mau.color.color_name : "";
                        chiTiet.unit_price = item.product.price;
                        chiTiet.quantity = gioHang[item.variant_id];

                        data.order_details.Add(chiTiet);
                    }

                    // Tăng số lượt sử dụng mã giảm giá
                    if (maGiamGia != null)
                    {
                        maGiamGia.used_count = (maGiamGia.used_count ?? 0) + 1;
                        maGiamGia.updated_at = DateTime.Now;
                    }

                    // Lưu chi tiết đơn và lượt sử dụng coupon
                    data.SaveChanges();
                    transaction.Commit();
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    System.Diagnostics.Trace.TraceError(ex.ToString());
                    TempData["CouponError"] = "Unable to place your order. Please try again.";
                    return RedirectToAction("Index", "Checkout");
                }
            }

            // Chỉ xóa giỏ hàng khi đã lưu đơn thành công
            Session["GioHang"] = null;
            Session["CartCount"] = 0;

            TempData["ThongBao"] = "Your order has been placed successfully!";
            return Redirect("~/Customer/Home/Index");
        }

        // Danh sách đơn hàng của khách hàng
        public ActionResult Index()
        {
            // Kiểm tra đăng nhập
            if (Session["UserID"] == null || Session["Role"] == null || Session["Role"].ToString() != "Customer")
            {
                TempData["ThongBao"] = "Please login to view your orders!";
                return RedirectToAction("Login", "Account");
            }

            int customerId = Convert.ToInt32(Session["UserID"]);

            // Chỉ lấy đơn hàng của khách hàng đang đăng nhập
            var danhSachDonHang = data.orders
                .Where(o => o.customer_id == customerId)
                .OrderByDescending(o => o.order_date)
                .ToList();

            return View("~/Views/Customer/Orders.cshtml", danhSachDonHang);
        }

        // Xem chi tiết đơn hàng
        public ActionResult Details(int id)
        {
            if (Session["UserID"] == null || Session["Role"] == null || Session["Role"].ToString() != "Customer")
            {
                TempData["ThongBao"] = "Please login to view your orders!";
                return RedirectToAction("Login", "Account");
            }

            int customerId = Convert.ToInt32(Session["UserID"]);

            // Kiểm tra đơn hàng thuộc về khách hàng đang đăng nhập
            var donHang = data.orders.FirstOrDefault(o => o.order_id == id && o.customer_id == customerId);
            if (donHang == null)
            {
                return HttpNotFound();
            }

            return View("~/Views/Customer/Details.cshtml", donHang);
        }

        // Khách hàng hủy đơn hàng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Cancel(int id)
        {
            // Kiểm tra đăng nhập
            if (Session["UserID"] == null || Session["Role"] == null || Session["Role"].ToString() != "Customer")
            {
                TempData["ThongBao"] = "Please login to cancel your order!";
                return RedirectToAction("Login", "Account");
            }

            int customerId = Convert.ToInt32(Session["UserID"]);

            using (var transaction = data.Database.BeginTransaction())
            {
                try
                {
                    // Khóa đơn hàng để tránh hủy đồng thời bởi khách hàng và nhân viên
                    data.Database.SqlQuery<int>(
                        @"SELECT order_id
                  FROM dbo.orders WITH (UPDLOCK, ROWLOCK)
                  WHERE order_id = @p0
                    AND customer_id = @p1",
                        id,
                        customerId
                    ).ToList();

                    var donHang = data.orders.FirstOrDefault(o => o.order_id == id && o.customer_id == customerId);
                    if (donHang == null)
                    {
                        transaction.Rollback();
                        return HttpNotFound();
                    }

                    // Chỉ cho phép hủy đơn chưa xác nhận
                    if (donHang.order_status != "Pending")
                    {
                        transaction.Rollback();
                        TempData["ThongBao"] = "This order can no longer be cancelled!";
                        return RedirectToAction("Index");
                    }

                    donHang.order_status = "Cancelled";
                    donHang.updated_at = DateTime.Now;

                    // Hoàn lại một lượt sử dụng mã giảm giá
                    if (donHang.coupon_id.HasValue)
                    {
                        data.Database.ExecuteSqlCommand(
                            @"UPDATE dbo.coupons
                      SET used_count =
                          CASE
                              WHEN ISNULL(used_count, 0) > 0
                              THEN used_count - 1
                              ELSE 0
                          END,
                          updated_at = SYSDATETIME()
                      WHERE coupon_id = @p0",
                            donHang.coupon_id.Value);
                    }

                    data.SaveChanges();
                    transaction.Commit();

                    TempData["ThongBao"] = "Your order has been cancelled successfully!";
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    System.Diagnostics.Trace.TraceError(ex.ToString());
                    TempData["ThongBao"] = "Unable to cancel your order.";
                }
            }

            return RedirectToAction("Index");
        }
    }
 }