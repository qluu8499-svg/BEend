using System;
using System.Collections.Generic;

namespace BE4_LUUTHANHQUAN.Models.ViewModel
{
    public class InventoryHistoryVM
    {
        public int InventoryTransactionID { get; set; }
        public int ProductID { get; set; }
        public string ProductName { get; set; }
        public string TransactionType { get; set; }
        public int Quantity { get; set; }
        public int BeforeQuantity { get; set; }
        public int AfterQuantity { get; set; }
        public string Note { get; set; }
        public string CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? OrderID { get; set; }
    }

    public class InventoryIndexVM
    {
        public IList<Product> Products { get; set; }
        public IList<InventoryHistoryVM> History { get; set; }
        public int LowStockCount { get; set; }
        public int TotalProducts { get; set; }
    }
}
