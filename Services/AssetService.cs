using MySql.Data.MySqlClient;
using LicenseApi.Models;
using Microsoft.AspNetCore.SignalR;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace LicenseApi.Services
{
    public class AssetService
    {
        private readonly string _connectionString;
        private readonly IHubContext<Hubs.NotificationHub> _hubContext;

        public AssetService(IConfiguration configuration, IHubContext<Hubs.NotificationHub> hubContext)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") 
                ?? "server=localhost;userid=root;password=;database=timetable_system";
            _hubContext = hubContext;
        }

        public async Task RunAssetMigrationAsync()
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string createAssetsTable = @"
                CREATE TABLE IF NOT EXISTS medical_assets (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    Name VARCHAR(255) NOT NULL,
                    SerialNumber VARCHAR(100) NOT NULL UNIQUE,
                    DepartmentId VARCHAR(255) NOT NULL,
                    Location VARCHAR(255),
                    Type VARCHAR(100) DEFAULT 'General',
                    Status VARCHAR(50) DEFAULT 'Operational',
                    LastMaintenanceDate DATETIME,
                    NextMaintenanceDate DATETIME,
                    WarrantyExpiry DATETIME
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            string createInventoryTable = @"
                CREATE TABLE IF NOT EXISTS inventory_items (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    Name VARCHAR(255) NOT NULL,
                    Category VARCHAR(100) DEFAULT 'General',
                    StockLevel INT DEFAULT 0,
                    Unit VARCHAR(50) DEFAULT 'pcs',
                    ReorderLevel INT DEFAULT 5,
                    DepartmentId VARCHAR(255) NOT NULL
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            using (var cmd = new MySqlCommand(createAssetsTable, conn))
                await cmd.ExecuteNonQueryAsync();

            using (var cmd = new MySqlCommand(createInventoryTable, conn))
                await cmd.ExecuteNonQueryAsync();

            // Seed Assets
            string checkAssets = "SELECT COUNT(*) FROM medical_assets";
            using (var cmd = new MySqlCommand(checkAssets, conn))
            {
                var count = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                if (count == 0)
                {
                    string seedAsset = "INSERT INTO medical_assets (Name, SerialNumber, DepartmentId, Location, Type, NextMaintenanceDate) VALUES " +
                        "('Ventilator-V1', 'SN-V100', 'NICU-2106', 'Room 101', 'Respiratory', @next), " +
                        "('BP Monitor Hub', 'SN-M502', 'NICU-2106', 'Central', 'Diagnostic', @next2)";
                    using var seedCmd = new MySqlCommand(seedAsset, conn);
                    seedCmd.Parameters.AddWithValue("@next", DateTime.UtcNow.AddDays(30));
                    seedCmd.Parameters.AddWithValue("@next2", DateTime.UtcNow.AddDays(15));
                    await seedCmd.ExecuteNonQueryAsync();
                }
            }

            // Seed Inventory
            string checkInv = "SELECT COUNT(*) FROM inventory_items";
            using (var cmd = new MySqlCommand(checkInv, conn))
            {
                var count = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                if (count == 0)
                {
                    string seedInv = "INSERT INTO inventory_items (Name, Category, StockLevel, Unit, ReorderLevel, DepartmentId) VALUES " +
                        "('Infant Oxygen Mask', 'Consumables', 50, 'pcs', 10, 'NICU-2106'), " +
                        "('Sterile Gowns (L)', 'Consumables', 100, 'pcs', 20, 'NICU-2106'), " +
                        "('Ethernet Cables (3m)', 'Spare Parts', 20, 'pcs', 5, 'FMESD-2101')";
                    using var seedCmd = new MySqlCommand(seedInv, conn);
                    await seedCmd.ExecuteNonQueryAsync();
                }
            }
        }

        public async Task<List<MedicalAsset>> GetAssetsAsync(string departmentId)
        {
            await RunAssetMigrationAsync();
            var assets = new List<MedicalAsset>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "SELECT * FROM medical_assets WHERE DepartmentId = @DeptId OR DepartmentId = 'GLOBAL-0001' OR DepartmentId = 'Global'";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@DeptId", departmentId);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                assets.Add(new MedicalAsset
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    Name = reader["Name"].ToString()!,
                    SerialNumber = reader["SerialNumber"].ToString()!,
                    DepartmentId = reader["DepartmentId"].ToString()!,
                    Location = reader["Location"]?.ToString(),
                    Type = reader["Type"].ToString()!,
                    Status = reader["Status"].ToString()!,
                    LastMaintenanceDate = reader["LastMaintenanceDate"] != DBNull.Value ? Convert.ToDateTime(reader["LastMaintenanceDate"]) : null,
                    NextMaintenanceDate = reader["NextMaintenanceDate"] != DBNull.Value ? Convert.ToDateTime(reader["NextMaintenanceDate"]) : null,
                    WarrantyExpiry = reader["WarrantyExpiry"] != DBNull.Value ? Convert.ToDateTime(reader["WarrantyExpiry"]) : null
                });
            }
            return assets;
        }

        public async Task<List<InventoryItem>> GetInventoryAsync(string departmentId)
        {
            await RunAssetMigrationAsync();
            var items = new List<InventoryItem>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "SELECT * FROM inventory_items WHERE DepartmentId = @DeptId OR DepartmentId = 'GLOBAL-0001' OR DepartmentId = 'Global'";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@DeptId", departmentId);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                items.Add(new InventoryItem
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    Name = reader["Name"].ToString()!,
                    Category = reader["Category"].ToString()!,
                    StockLevel = Convert.ToInt32(reader["StockLevel"]),
                    Unit = reader["Unit"].ToString()!,
                    ReorderLevel = Convert.ToInt32(reader["ReorderLevel"]),
                    DepartmentId = reader["DepartmentId"].ToString()!
                });
            }
            return items;
        }

        public async Task<bool> UpdateAssetStatusAsync(int assetId, string status)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "UPDATE medical_assets SET Status = @Status WHERE Id = @Id";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Id", assetId);
            cmd.Parameters.AddWithValue("@Status", status);

            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            if (success) await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
            return success;
        }

        public async Task<bool> UpdateStockLevelAsync(int itemId, int change)
        {
            await RunAssetMigrationAsync();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "UPDATE inventory_items SET StockLevel = StockLevel + @Change WHERE Id = @Id";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Id", itemId);
            cmd.Parameters.AddWithValue("@Change", change);

            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            if (success) await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
            return success;
        }
    }
}
