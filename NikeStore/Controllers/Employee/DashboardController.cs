using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.UI;

{
    switch (Normalize(target))
    {
        case Paid: return "Đã nhận tiền";
        case Failed: return "Thanh toán thất bại";
        default: return target;
    }
}
    }

    public static class StaffFormat
{
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    public static string Money(decimal value)
    {
        return value.ToString("#,##0", Vi) + " ₫";
    }

    public static string Money(decimal? value)
    {
        return value.HasValue ? Money(value.Value) : "-";
    }

    public static string Date(DateTime? value)
    {
        return value.HasValue ? value.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "-";
    }

    public static string DateTimeText(DateTime? value)
    {
        return value.HasValue ? value.Value.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) : "-";
    }

    public static string Today()
    {
        return DateTime.Now.ToString("dddd, dd/MM/yyyy", Vi).ToUpper(Vi);
    }

    public static string Method(string method)
    {
        if (string.IsNullOrWhiteSpace(method)) return "-";
        if (string.Equals(method, "COD", StringComparison.OrdinalIgnoreCase)) return "Thanh toán khi nhận hàng (COD)";
        if (string.Equals(method, "BankTransfer", StringComparison.OrdinalIgnoreCase)) return "Chuyển khoản ngân hàng";
        return method;
    }

    public static string Movement(string type)
    {
        switch ((type ?? "").Trim().ToLowerInvariant())
        {
            case "sale": return "Bán hàng";
            case "cancelreturn": return "Hoàn kho (hủy đơn)";
            case "import": return "Nhập kho";
            case "adjustment": return "Điều chỉnh";
            default: return type;
        }
    }

    public static string Initial(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "?";
        return name.Trim().Substring(0, 1).ToUpperInvariant();
    }

    public static string Size(decimal size)
    {
        return size.ToString("0.#", CultureInfo.InvariantCulture);
    }
}

public class OrderRowVM
{
    public int OrderId { get; set; }
    public string Code { get; set; }
    public DateTime? OrderDate { get; set; }
    public string Recipient { get; set; }
    public string Phone { get; set; }
    public int ItemCount { get; set; }
    public decimal Total { get; set; }
    public string RawStatus { get; set; }
    public string PaymentMethod { get; set; }
    public string PaymentStatus { get; set; }

    public string Status { get { return OrderStatus.Normalize(RawStatus); } }
    public string PayStatus { get { return NikeStore.ViewModels.Employee.PaymentStatus.Normalize(this.PaymentStatus); } }
}

public class LowStockVM
{
    public string ProductName { get; set; }
    public string ColorName { get; set; }
    public decimal SizeValue { get; set; }
    public string Sku { get; set; }
    public int Stock { get; set; }
}

public class DashboardVM
{
    public DashboardVM()
    {
        StatusCounts = new Dictionary<string, int>();
        PendingOrders = new List<OrderRowVM>();
        LowStock = new List<LowStockVM>();
    }

    public Dictionary<string, int> StatusCounts { get; set; }
    public int OrdersToday { get; set; }
    public int AwaitingPayment { get; set; }
    public List<OrderRowVM> PendingOrders { get; set; }
    public List<LowStockVM> LowStock { get; set; }
    public int LowStockCount { get; set; }
    public int LowStockThreshold { get; set; }

    public int Count(string status)
    {
        int n;
        return StatusCounts.TryGetValue(status, out n) ? n : 0;
    }
}
}
