/*
    SUA LOI: Invalid object name 'dbo.InventoryTransaction'
    Du an: BE4_LUUTHANHQUAN
    Database dung theo Web.config: localhost\SQLExpress / MyStore

    Huong dan:
    1. Mo SQL Server Management Studio (SSMS).
    2. Ket noi: localhost\SQLExpress (Windows Authentication).
    3. Mo file nay va Execute (F5).
    4. Chay cau lenh kiem tra o cuoi file.
*/
USE [MyStore];
GO

IF DB_NAME() <> N'MyStore'
BEGIN
    THROW 50001, N'Ban dang chay sai database. Hay chon database MyStore.', 1;
END
GO

-- Dam bao cac cot ton kho co tren bang san pham.
IF COL_LENGTH(N'dbo.Product', N'QuantityInStock') IS NULL
BEGIN
    ALTER TABLE dbo.Product
    ADD QuantityInStock INT NOT NULL
        CONSTRAINT DF_Product_QuantityInStock DEFAULT (0);
END
GO

IF COL_LENGTH(N'dbo.Product', N'QuantitySold') IS NULL
BEGIN
    ALTER TABLE dbo.Product
    ADD QuantitySold INT NOT NULL
        CONSTRAINT DF_Product_QuantitySold DEFAULT (0);
END
GO

-- Tao bang lich su nhap/xuat kho neu chua ton tai.
IF OBJECT_ID(N'dbo.InventoryTransaction', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InventoryTransaction
    (
        InventoryTransactionID INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_InventoryTransaction PRIMARY KEY,
        ProductID INT NOT NULL,
        TransactionType NVARCHAR(10) NOT NULL,
        Quantity INT NOT NULL,
        BeforeQuantity INT NOT NULL,
        AfterQuantity INT NOT NULL,
        Note NVARCHAR(500) NULL,
        CreatedBy NVARCHAR(255) NOT NULL,
        CreatedAt DATETIME NOT NULL
            CONSTRAINT DF_InventoryTransaction_CreatedAt DEFAULT (GETDATE()),
        OrderID INT NULL,
        CONSTRAINT FK_InventoryTransaction_Product
            FOREIGN KEY (ProductID) REFERENCES dbo.Product(ProductID),
        CONSTRAINT CK_InventoryTransaction_Type
            CHECK (TransactionType IN (N'IN', N'OUT')),
        CONSTRAINT CK_InventoryTransaction_Quantity
            CHECK (Quantity > 0)
    );
END
GO

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_InventoryTransaction_Product_CreatedAt'
      AND object_id = OBJECT_ID(N'dbo.InventoryTransaction')
)
BEGIN
    CREATE INDEX IX_InventoryTransaction_Product_CreatedAt
    ON dbo.InventoryTransaction(ProductID, CreatedAt DESC);
END
GO

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_InventoryTransaction_OrderID'
      AND object_id = OBJECT_ID(N'dbo.InventoryTransaction')
)
BEGIN
    CREATE INDEX IX_InventoryTransaction_OrderID
    ON dbo.InventoryTransaction(OrderID)
    WHERE OrderID IS NOT NULL;
END
GO

-- KET QUA KIEM TRA: phai tra ve 1 va ten bang dbo.InventoryTransaction.
SELECT
    DB_NAME() AS CurrentDatabase,
    OBJECT_ID(N'dbo.InventoryTransaction', N'U') AS InventoryTransactionObjectID,
    CASE WHEN OBJECT_ID(N'dbo.InventoryTransaction', N'U') IS NOT NULL
         THEN N'OK - Da co bang lich su ton kho'
         ELSE N'LOI - Chua co bang'
    END AS Result;
GO
