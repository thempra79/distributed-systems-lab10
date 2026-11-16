-- Локальный запуск без Docker (SSMS). В Docker схему создаёт сервер сам.
IF DB_ID(N'TicketsLab9_Primary') IS NULL
    CREATE DATABASE TicketsLab9_Primary;
GO
USE TicketsLab9_Primary;
GO
IF OBJECT_ID('dbo.Tickets') IS NOT NULL DROP TABLE dbo.Tickets;
IF OBJECT_ID('dbo.Customers') IS NOT NULL DROP TABLE dbo.Customers;
IF OBJECT_ID('dbo.Seats') IS NOT NULL DROP TABLE dbo.Seats;
IF OBJECT_ID('dbo.Events') IS NOT NULL DROP TABLE dbo.Events;
GO
CREATE TABLE dbo.Events (
  Id INT PRIMARY KEY,
  Title NVARCHAR(200) NOT NULL,
  Venue NVARCHAR(200) NOT NULL,
  Price DECIMAL(18,2) NOT NULL,
  AvailablePlaces INT NOT NULL
);
CREATE TABLE dbo.Seats (
  Id INT PRIMARY KEY,
  EventId INT NOT NULL REFERENCES dbo.Events(Id),
  [Row] NVARCHAR(10) NOT NULL,
  Number INT NOT NULL,
  Status NVARCHAR(50) NOT NULL
);
CREATE TABLE dbo.Customers (
  Id INT IDENTITY(1,1) PRIMARY KEY,
  Name NVARCHAR(200) NOT NULL,
  Email NVARCHAR(200) NOT NULL UNIQUE
);
CREATE TABLE dbo.Tickets (
  Id INT IDENTITY(1,1) PRIMARY KEY,
  EventId INT NOT NULL REFERENCES dbo.Events(Id),
  SeatId INT NOT NULL REFERENCES dbo.Seats(Id),
  CustomerId INT NOT NULL REFERENCES dbo.Customers(Id),
  Status NVARCHAR(50) NOT NULL
);
GO
INSERT INTO Events (Id, Title, Venue, Price, AvailablePlaces)
VALUES (1, N'Концерт', N'DK Gorbunova', 1500, 3);
INSERT INTO Seats (Id, EventId, [Row], Number, Status) VALUES
(1, 1, N'A', 1, N'Free'),
(2, 1, N'A', 2, N'Free'),
(3, 1, N'A', 3, N'Free');
GO

IF DB_ID(N'TicketsLab9_Replica') IS NULL
    CREATE DATABASE TicketsLab9_Replica;
GO
USE TicketsLab9_Replica;
GO
IF OBJECT_ID('dbo.Tickets') IS NOT NULL DROP TABLE dbo.Tickets;
IF OBJECT_ID('dbo.Customers') IS NOT NULL DROP TABLE dbo.Customers;
IF OBJECT_ID('dbo.Seats') IS NOT NULL DROP TABLE dbo.Seats;
IF OBJECT_ID('dbo.Events') IS NOT NULL DROP TABLE dbo.Events;
GO
CREATE TABLE dbo.Events (
  Id INT PRIMARY KEY,
  Title NVARCHAR(200) NOT NULL,
  Venue NVARCHAR(200) NOT NULL,
  Price DECIMAL(18,2) NOT NULL,
  AvailablePlaces INT NOT NULL
);
CREATE TABLE dbo.Seats (
  Id INT PRIMARY KEY,
  EventId INT NOT NULL REFERENCES dbo.Events(Id),
  [Row] NVARCHAR(10) NOT NULL,
  Number INT NOT NULL,
  Status NVARCHAR(50) NOT NULL
);
CREATE TABLE dbo.Customers (
  Id INT IDENTITY(1,1) PRIMARY KEY,
  Name NVARCHAR(200) NOT NULL,
  Email NVARCHAR(200) NOT NULL UNIQUE
);
CREATE TABLE dbo.Tickets (
  Id INT IDENTITY(1,1) PRIMARY KEY,
  EventId INT NOT NULL REFERENCES dbo.Events(Id),
  SeatId INT NOT NULL REFERENCES dbo.Seats(Id),
  CustomerId INT NOT NULL REFERENCES dbo.Customers(Id),
  Status NVARCHAR(50) NOT NULL
);
GO
INSERT INTO Events (Id, Title, Venue, Price, AvailablePlaces)
VALUES (1, N'Концерт', N'DK Gorbunova', 1500, 3);
INSERT INTO Seats (Id, EventId, [Row], Number, Status) VALUES
(1, 1, N'A', 1, N'Free'),
(2, 1, N'A', 2, N'Free'),
(3, 1, N'A', 3, N'Free');
GO
