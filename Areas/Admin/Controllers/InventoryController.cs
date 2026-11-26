using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Data.Entity;
using System.Web.Mvc;
using BE4_LUUTHANHQUAN.Models;
using BE4_LUUTHANHQUAN.Models.ViewModel;

namespace BE4_LUUTHANHQUAN.Areas.Admin.Controllers
{
    [Authorize(Roles = "A,Admin")]
    public class InventoryController : Controller
    {
        private readonly MyStoreEntities db = new MyStoreEntities();

        public ActionResult Index(string keyword, string type)
        {
            var products = db.Products.Include(p => p.Category).AsQueryable();
            if (!String.IsNullOrWhiteSpace(keyword))
                products = products.Where(p => p.ProductName.Contains(keyword));
            if (type == "low") products = products.Where(p => p.QuantityInStock <= 5);

            var history = db.Database.SqlQuery<InventoryHistoryVM>(@"
                SELECT TOP 100 t.InventoryTransactionID, t.ProductID, p.ProductName,
                       t.TransactionType, t.Quantity, t.BeforeQuantity, t.AfterQuantity,
                       t.Note, t.CreatedBy, t.CreatedAt, t.OrderID
                FROM dbo.InventoryTransaction t
                INNER JOIN dbo.Product p ON p.ProductID = t.ProductID
                ORDER BY t.CreatedAt DESC, t.InventoryTransactionID DESC").ToList();

            return View(new InventoryIndexVM
            {
                Products = products.OrderBy(p => p.ProductName).ToList(),
                History = history,
                LowStockCount = db.Products.Count(p => p.QuantityInStock <= 5),
                TotalProducts = db.Products.Count()
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Adjust(int productId, string transactionType, int quantity, string note)
        {
            if (quantity <= 0 || (transactionType != "IN" && transactionType != "OUT"))
            {
                TempData["InventoryError"] = "Vui lòng chọn loại giao dịch hợp lệ và nhập số lượng lớn hơn 0.";
                return RedirectToAction("Index");
            }

            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                try
                {
                    var product = db.Products.SqlQuery("SELECT * FROM dbo.Product WITH (UPDLOCK, ROWLOCK) WHERE ProductID = @p0", productId).FirstOrDefault();
                    if (product == null) throw new InvalidOperationException("Không tìm thấy sản phẩm.");
                    int before = product.QuantityInStock;
                    if (transactionType == "OUT" && quantity > before)
                        throw new InvalidOperationException("Số lượng xuất vượt quá tồn kho hiện tại (" + before + ").");
                    int after = transactionType == "IN" ? checked(before + quantity) : before - quantity;
                    product.QuantityInStock = after;
                    db.Products.Attach(product);
                    db.Entry(product).Property(p => p.QuantityInStock).IsModified = true;
                    db.SaveChanges();
                    db.Database.ExecuteSqlCommand(@"
                        INSERT INTO dbo.InventoryTransaction
                            (ProductID, TransactionType, Quantity, BeforeQuantity, AfterQuantity, Note, CreatedBy, CreatedAt, OrderID)
                        VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, GETDATE(), NULL)",
                        productId, transactionType, quantity, before, after,
                        String.IsNullOrWhiteSpace(note) ? (object)DBNull.Value : note.Trim(), User.Identity.Name);
                    tx.Commit();
                    TempData["InventoryMessage"] = (transactionType == "IN" ? "Nhập kho" : "Xuất kho") + " thành công. Tồn kho mới: " + after + ".";
                }
                catch (Exception ex)
                {
                    tx.Rollback();
                    TempData["InventoryError"] = ex.GetBaseException().Message;
                }
            }
            return RedirectToAction("Index");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}
