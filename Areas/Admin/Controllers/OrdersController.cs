using System;
using System.Linq;
using System.Data.Entity;
using System.Data;
using System.Web.Mvc;
using BE4_LUUTHANHQUAN.Models;
using PagedList;

namespace BE4_LUUTHANHQUAN.Areas.Admin.Controllers
{
    [Authorize(Roles = "A,Admin")]
    public class OrdersController : Controller
    {
        private readonly MyStoreEntities db = new MyStoreEntities();

        // Giữ keyword/status để các liên kết cũ vẫn hoạt động; bổ sung bộ lọc theo đề.
        public ActionResult Index(string customerName, string paymentStatus, DateTime? fromDate,
            DateTime? toDate, int? page, string keyword, string status, string sortOrder)
        {
            customerName = String.IsNullOrWhiteSpace(customerName) ? keyword : customerName;
            paymentStatus = String.IsNullOrWhiteSpace(paymentStatus) ? status : paymentStatus;
            var query = db.Orders.Include("Customer").Include("OrderDetails.Product").AsQueryable();
            if (!String.IsNullOrWhiteSpace(customerName))
            {
                customerName = customerName.Trim();
                // Tim tren thong tin khach hang va san pham trong don.
                // Cac dieu kien duoc dich xuong SQL boi Entity Framework.
                query = query.Where(o =>
                    (o.Customer != null &&
                        ((o.Customer.CustomerName != null && o.Customer.CustomerName.Contains(customerName)) ||
                         (o.Customer.CustomerPhone != null && o.Customer.CustomerPhone.Contains(customerName)) ||
                         (o.Customer.CustomerEmail != null && o.Customer.CustomerEmail.Contains(customerName)) ||
                         (o.Customer.Username != null && o.Customer.Username.Contains(customerName)))) ||
                    o.OrderDetails.Any(d => d.Product != null &&
                        d.Product.ProductName != null && d.Product.ProductName.Contains(customerName)));
            }
            if (!String.IsNullOrWhiteSpace(paymentStatus))
            {
                var selected = paymentStatus.Trim();
                if (selected == "Chờ thanh toán")
                    query = query.Where(o => o.PaymentStatus == "Chờ thanh toán" || o.PaymentStatus == "Chưa thanh toán" || o.PaymentStatus == "Chờ xác nhận");
                else if (selected == "Đang vận chuyển")
                    query = query.Where(o => o.PaymentStatus == "Đang vận chuyển" || o.PaymentStatus == "Đang giao");
                else query = query.Where(o => o.PaymentStatus == selected);
            }
            if (fromDate.HasValue) query = query.Where(o => o.OrderDate >= fromDate.Value);
            if (toDate.HasValue)
            {
                var toDateExclusive = toDate.Value.Date.AddDays(1);
                query = query.Where(o => o.OrderDate < toDateExclusive);
            }

            ViewBag.CustomerName = customerName;
            ViewBag.PaymentStatus = paymentStatus;
            ViewBag.FromDate = fromDate.HasValue ? fromDate.Value.ToString("yyyy-MM-dd") : "";
            ViewBag.ToDate = toDate.HasValue ? toDate.Value.ToString("yyyy-MM-dd") : "";
            ViewBag.SortOrder = sortOrder;
            switch (sortOrder)
            {
                case "date_asc": query = query.OrderBy(o => o.OrderDate).ThenBy(o => o.OrderID); break;
                case "amount_desc": query = query.OrderByDescending(o => o.TotalAmount).ThenByDescending(o => o.OrderDate); break;
                case "amount_asc": query = query.OrderBy(o => o.TotalAmount).ThenByDescending(o => o.OrderDate); break;
                case "customer_asc": query = query.OrderBy(o => o.Customer.CustomerName).ThenByDescending(o => o.OrderDate); break;
                default: query = query.OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.OrderID); break;
            }
            return View(query.ToPagedList(Math.Max(1, page ?? 1), 15));
        }

        public ActionResult Details(int id)
        {
            var order = db.Orders.Include("Customer").Include("OrderDetails.Product").FirstOrDefault(o => o.OrderID == id);
            return order == null ? (ActionResult)HttpNotFound() : View(order);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult UpdateStatus(int id, string status)
        {
            var allowed = new[] { "Chờ thanh toán", "Chờ xác nhận", "Chưa thanh toán", "Đang xử lý", "Đang vận chuyển", "Đang giao", "Đã giao", "Đã hủy" };
            if (String.IsNullOrWhiteSpace(status) || !allowed.Contains(status)) return new HttpStatusCodeResult(400);
            var order = db.Orders.Include(o => o.OrderDetails).FirstOrDefault(o => o.OrderID == id);
            if (order == null) return HttpNotFound();

            bool confirmed = status == "Đang xử lý" || status == "Đang vận chuyển" || status == "Đang giao" || status == "Đã giao";
            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                try
                {
                    // Chỉ trừ kho một lần cho mỗi đơn hàng, khi chuyển sang trạng thái đã xác nhận.
                    if (confirmed)
                    {
                        int alreadyDeducted = db.Database.SqlQuery<int>(
                            "SELECT COUNT(1) FROM dbo.InventoryTransaction WHERE OrderID = @p0 AND TransactionType = 'OUT'", id).Single();
                        if (alreadyDeducted == 0)
                        {
                            var quantities = order.OrderDetails.GroupBy(d => d.ProductID)
                                .Select(g => new { ProductID = g.Key, Quantity = g.Sum(x => x.Quantity) }).ToList();
                            foreach (var line in quantities)
                            {
                                var product = db.Products.SqlQuery("SELECT * FROM dbo.Product WITH (UPDLOCK, ROWLOCK) WHERE ProductID = @p0", line.ProductID).FirstOrDefault();
                                if (product == null) throw new InvalidOperationException("Không tìm thấy sản phẩm mã " + line.ProductID + ".");
                                if (product.QuantityInStock < line.Quantity)
                                    throw new InvalidOperationException("Không đủ tồn kho cho sản phẩm '" + product.ProductName + "'. Còn " + product.QuantityInStock + ", đơn cần " + line.Quantity + ".");
                                int before = product.QuantityInStock;
                                product.QuantityInStock -= line.Quantity;
                                product.QuantitySold += line.Quantity;
                                db.Products.Attach(product);
                                db.Entry(product).Property(p => p.QuantityInStock).IsModified = true;
                                db.Entry(product).Property(p => p.QuantitySold).IsModified = true;
                                db.SaveChanges();
                                db.Database.ExecuteSqlCommand(@"
                                    INSERT INTO dbo.InventoryTransaction
                                        (ProductID, TransactionType, Quantity, BeforeQuantity, AfterQuantity, Note, CreatedBy, CreatedAt, OrderID)
                                    VALUES (@p0, 'OUT', @p1, @p2, @p3, @p4, @p5, GETDATE(), @p6)",
                                    line.ProductID, line.Quantity, before, product.QuantityInStock,
                                    "Xuất kho tự động khi xác nhận đơn hàng #" + id, User.Identity.Name, id);
                            }
                        }
                    }
                    order.PaymentStatus = status;
                    db.SaveChanges();
                    tx.Commit();
                    TempData["OrderMessage"] = "Đã cập nhật trạng thái đơn hàng #" + id + (confirmed ? " và kiểm tra/trừ tồn kho." : ".");
                }
                catch (Exception ex)
                {
                    tx.Rollback();
                    TempData["OrderMessage"] = "Không thể cập nhật đơn hàng: " + ex.GetBaseException().Message;
                }
            }
            return RedirectToAction("Details", new { id = id });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}
