using System;
using System.Linq;
using NikeStore.Models;

namespace NikeStore.Infrastructure
{
    public static class CouponService
    {
        public static bool TryApply(
            NikeStoreDBEntities data,
            string couponCode,
            decimal subtotal,
            out coupon selectedCoupon,
            out decimal discount,
            out string message,
            bool lockForUpdate = false)
        {
            selectedCoupon = null;
            discount = 0;
            message = "";

            couponCode = (couponCode ?? "")
                .Trim()
                .ToUpperInvariant();

            // Kiểm tra mã trống
            if (string.IsNullOrWhiteSpace(couponCode))
            {
                message = "Please enter a coupon code.";
                return false;
            }

            if (couponCode.Length > 30)
            {
                message = "Invalid coupon code.";
                return false;
            }

            // Khóa mã khi xác nhận đặt hàng
            // để tránh vượt quá giới hạn sử dụng
            if (lockForUpdate)
            {
                data.Database.SqlQuery<int>(
                    @"SELECT coupon_id
                      FROM dbo.coupons WITH (UPDLOCK, HOLDLOCK)
                      WHERE UPPER(code) = @p0",
                    couponCode
                ).ToList();
            }

            // Tìm mã giảm giá
            var maGiamGia = data.coupons.FirstOrDefault(c =>
                c.code.ToUpper() == couponCode);

            if (maGiamGia == null)
            {
                message = "Coupon code does not exist.";
                return false;
            }

            // Kiểm tra trạng thái
            if (maGiamGia.is_active != true)
            {
                message = "This coupon is inactive.";
                return false;
            }

            DateTime now = DateTime.Now;

            // Kiểm tra thời gian bắt đầu
            if (now < maGiamGia.start_at)
            {
                message = "This coupon is not available yet.";
                return false;
            }

            // Kiểm tra thời gian hết hạn
            if (now > maGiamGia.end_at)
            {
                message = "This coupon has expired.";
                return false;
            }

            // Kiểm tra số lượt sử dụng
            if (maGiamGia.usage_limit.HasValue &&
                (maGiamGia.used_count ?? 0) >=
                maGiamGia.usage_limit.Value)
            {
                message = "This coupon has reached its usage limit.";
                return false;
            }

            // Kiểm tra giá trị đơn hàng tối thiểu
            if (subtotal < (maGiamGia.min_order_value ?? 0))
            {
                message = "Minimum order value is " +
                    (maGiamGia.min_order_value ?? 0)
                    .ToString("N0") + " VND.";

                return false;
            }

            if (maGiamGia.discount_value <= 0)
            {
                message = "Invalid discount value.";
                return false;
            }

            // Tính số tiền giảm
            string discountType =
                (maGiamGia.discount_type ?? "")
                .Trim()
                .ToLowerInvariant();

            if (discountType == "percent")
            {
                if (maGiamGia.discount_value > 100)
                {
                    message = "Invalid discount percentage.";
                    return false;
                }

                discount = subtotal *
                    maGiamGia.discount_value / 100m;
            }
            else if (discountType == "fixed" ||
                     discountType == "amount")
            {
                discount = maGiamGia.discount_value;
            }
            else
            {
                message = "Invalid discount type.";
                return false;
            }

            // Giới hạn mức giảm tối đa
            if (maGiamGia.max_discount.HasValue)
            {
                discount = Math.Min(
                    discount,
                    maGiamGia.max_discount.Value);
            }

            // Không cho tổng tiền sau giảm bị âm
            discount = Math.Max(0,
                Math.Min(discount, subtotal));

            discount = Math.Round(
                discount, 2,
                MidpointRounding.AwayFromZero);

            selectedCoupon = maGiamGia;
            message = "Coupon applied successfully!";

            return true;
        }
    }
}