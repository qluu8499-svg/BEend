/*
    QUAN LY TON KHO - BE4 / MyStore
    Sao luu database truoc khi chay.
    Chay tren database MyStore bang SQL Server Management Studio.
    Sau khi chay, mo lai website. Neu EDMX chua co QuantityInStock/QuantitySold,
    chon Update Model from Database > Refresh Product.
*/
IF COL_LENGTH('dbo.Product', 'QuantityInStock') IS NULL
    ALTER TABLE dbo.Product ADD QuantityInStock INT NOT NULL CONSTRAINT DF_Product_QuantityInStock DEFAULT (0);
GO
IF COL_LENGTH('dbo.Product', 'QuantitySold') IS NULL
    ALTER TABLE dbo.Product ADD QuantitySold INT NOT NULL CONSTRAINT DF_Product_QuantitySold DEFAULT (0);
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Product_Quantity_NonNegative')
    ALTER TABLE dbo.Product WITH CHECK ADD CONSTRAINT CK_Product_Quantity_NonNegative CHECK (QuantityInStock >= 0 AND QuantitySold >= 0);
GO
IF OBJECT_ID('dbo.InventoryTransaction', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.InventoryTransaction
    (
        InventoryTransactionID INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ProductID INT NOT NULL,
        TransactionType NVARCHAR(10) NOT NULL,
        Quantity INT NOT NULL,
        BeforeQuantity INT NOT NULL,
        AfterQuantity INT NOT NULL,
        Note NVARCHAR(500) NULL,
        CreatedBy NVARCHAR(255) NOT NULL,
        CreatedAt DATETIME NOT NULL CONSTRAINT DF_InventoryTransaction_CreatedAt DEFAULT(GETDATE()),
        OrderID INT NULL,
        CONSTRAINT FK_InventoryTransaction_Product FOREIGN KEY(ProductID) REFERENCES dbo.Product(ProductID),
        CONSTRAINT CK_InventoryTransaction_Type CHECK(TransactionType IN ('IN','OUT')),
        CONSTRAINT CK_InventoryTransaction_Quantity CHECK(Quantity > 0)
    );
    CREATE INDEX IX_InventoryTransaction_Product_CreatedAt ON dbo.InventoryTransaction(ProductID, CreatedAt DESC);
    CREATE INDEX IX_InventoryTransaction_OrderID ON dbo.InventoryTransaction(OrderID) WHERE OrderID IS NOT NULL;
END
GO
