-- Практическая работа № 3. Выполните весь файл в SSMS.
-- Существующие данные не удаляются. Менеджера создаёт API при первом запуске.
USE [master];
GO
IF DB_ID(N'ClothingShop') IS NULL
    EXEC(N'CREATE DATABASE [ClothingShop]');
GO
USE [ClothingShop];
GO
IF DB_NAME() <> N'ClothingShop' THROW 50001, N'Не удалось выбрать ClothingShop.', 1;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
CREATE TABLE dbo.Users (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Phone NVARCHAR(30) NOT NULL,
    Address NVARCHAR(300) NOT NULL,
    Login NVARCHAR(50) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(MAX) NOT NULL,
    Role NVARCHAR(20) NOT NULL DEFAULT N'User' CHECK (Role IN (N'User',N'Manager'))
);

IF OBJECT_ID(N'dbo.ClothingTypes', N'U') IS NULL
CREATE TABLE dbo.ClothingTypes (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Name NVARCHAR(100) NOT NULL UNIQUE
);

IF OBJECT_ID(N'dbo.Clothes', N'U') IS NULL
CREATE TABLE dbo.Clothes (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Title NVARCHAR(200) NOT NULL,
    Price DECIMAL(10,2) NOT NULL CHECK (Price >= 0),
    Description NVARCHAR(MAX) NOT NULL,
    PurchaseCount INT NOT NULL DEFAULT 0,
    IsAvailable BIT NOT NULL DEFAULT 1,
    TypeId INT NOT NULL REFERENCES dbo.ClothingTypes(Id)
);

IF OBJECT_ID(N'dbo.ClothingSizes', N'U') IS NULL
CREATE TABLE dbo.ClothingSizes (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Letter NVARCHAR(10) NOT NULL,
    Number INT NOT NULL,
    Stock INT NOT NULL CONSTRAINT CK_Stock CHECK (Stock >= 0),
    ClothingId INT NOT NULL REFERENCES dbo.Clothes(Id),
    UNIQUE (ClothingId, Letter, Number)
);

IF OBJECT_ID(N'dbo.Orders', N'U') IS NULL
CREATE TABLE dbo.Orders (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    Status NVARCHAR(30) NOT NULL DEFAULT N'New'
        CHECK (Status IN (N'New',N'Processing',N'Shipped',N'Completed',N'Cancelled')),
    UserId INT NOT NULL REFERENCES dbo.Users(Id)
);

IF OBJECT_ID(N'dbo.OrderItems', N'U') IS NULL
CREATE TABLE dbo.OrderItems (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    OrderId INT NOT NULL REFERENCES dbo.Orders(Id) ON DELETE CASCADE,
    SizeId INT NOT NULL REFERENCES dbo.ClothingSizes(Id),
    Quantity INT NOT NULL CONSTRAINT CK_Quantity CHECK (Quantity > 0),
    UnitPrice DECIMAL(10,2) NOT NULL CHECK (UnitPrice >= 0),
    UNIQUE(OrderId, SizeId)
);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.Orders') AND name=N'IX_Orders_UserId_Status')
    CREATE INDEX IX_Orders_UserId_Status ON dbo.Orders(UserId, Status);

-- Начальное заполнение. При повторном запуске остатки сохраняются.
IF NOT EXISTS (SELECT 1 FROM dbo.Clothes)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.ClothingTypes WHERE Name=N'Футболка')
        INSERT INTO dbo.ClothingTypes(Name) VALUES(N'Футболка');
    IF NOT EXISTS (SELECT 1 FROM dbo.ClothingTypes WHERE Name=N'Худи')
        INSERT INTO dbo.ClothingTypes(Name) VALUES(N'Худи');

    DECLARE @shirt INT=(SELECT Id FROM dbo.ClothingTypes WHERE Name=N'Футболка');
    DECLARE @hoodie INT=(SELECT Id FROM dbo.ClothingTypes WHERE Name=N'Худи');
    INSERT INTO dbo.Clothes(Title,Price,Description,TypeId,PurchaseCount,IsAvailable)
    VALUES (N'Белая футболка',1290,N'Хлопковая футболка свободного кроя.',@shirt,0,1),
           (N'Чёрная футболка',1490,N'Базовая футболка чёрного цвета.',@shirt,0,1),
           (N'Серое худи',2990,N'Тёплое худи с капюшоном.',@hoodie,0,1);

    INSERT INTO dbo.ClothingSizes(ClothingId,Letter,Number,Stock)
    SELECT c.Id,v.Letter,v.SizeNumber,v.Stock
    FROM (VALUES
        (N'Белая футболка',N'S',44,10),(N'Белая футболка',N'M',46,20),
        (N'Белая футболка',N'L',48,15),(N'Чёрная футболка',N'M',46,12),
        (N'Чёрная футболка',N'L',48,8),(N'Серое худи',N'M',46,6),
        (N'Серое худи',N'XL',50,5)
    ) AS v(Title,Letter,SizeNumber,Stock)
    JOIN dbo.Clothes AS c ON c.Title=v.Title;
END;
COMMIT TRANSACTION;
GO
IF DB_NAME() = N'ClothingShop'
SELECT c.Id,c.Title,c.Price,t.Name AS ClothingType,s.Id AS SizeId,s.Letter,s.Number,s.Stock
FROM dbo.Clothes c JOIN dbo.ClothingTypes t ON c.TypeId=t.Id
JOIN dbo.ClothingSizes s ON s.ClothingId=c.Id ORDER BY c.Id,s.Number;
GO
