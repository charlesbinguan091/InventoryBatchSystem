using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;


// INVENTORY BATCH SYSTEM


namespace InventoryBatchSystem
{
    class Program
    {
        static string dataFolder = "Data";
        static string filePath = Path.Combine(dataFolder, "records.txt");
        static string auditPath = Path.Combine(dataFolder, "audit.log");

        static void Main(string[] args)
        {
            Storage.Initialize(dataFolder, filePath, auditPath);
            AuditLogger.Log("SYSTEM", "Application Started");

            while (true)
            {
                Console.WriteLine("\n=== INVENTORY BATCH SYSTEM ===");
                Console.WriteLine("1. Add Record");
                Console.WriteLine("2. View Records");
                Console.WriteLine("3. Update Record");
                Console.WriteLine("4. Delete Record (Soft)");
                Console.WriteLine("5. Hard Delete Record");
                Console.WriteLine("6. Generate Report");
                Console.WriteLine("0. Exit");
                Console.Write("Select: ");

                string choice = Console.ReadLine();

                try
                {
                    switch (choice)
                    {
                        case "1": AddRecord(); break;
                        case "2": ViewRecords(); break;
                        case "3": UpdateRecord(); break;
                        case "4": DeleteRecord(false); break;
                        case "5": DeleteRecord(true); break;
                        case "6": ReportGenerator.Generate(filePath); break;
                        case "0": AuditLogger.Log("SYSTEM", "Application Exit"); return;
                        default: Console.WriteLine("Invalid option."); break;
                    }
                }
                catch (Exception ex)
                {
                    AuditLogger.Log("ERROR", ex.Message);
                    Console.WriteLine("Error occurred: " + ex.Message);
                }
            }
        }

        // ADD 
        static void AddRecord()
        {
            Console.Write("Product Name: ");
            string name = Console.ReadLine();

            Console.Write("Category: ");
            string category = Console.ReadLine();

            Console.Write("Quantity: ");
            int qty = Validation.ToInt(Console.ReadLine());

            Console.Write("Supplier: ");
            string supplier = Console.ReadLine();

            if (!Validation.IsValid(name, category, supplier))
            {
                Console.WriteLine("Invalid input.");
                return;
            }

            var record = new InventoryRecord
            {
                RecordId = Guid.NewGuid().ToString(),
                ProductName = name,
                Category = category,
                Quantity = qty,
                Supplier = supplier,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                IsActive = true
            };

            record.Checksum = ChecksumHelper.Generate(record);

            File.AppendAllText(filePath, record.Serialize() + Environment.NewLine);
            AuditLogger.Log("ADD", record.RecordId);

            Console.WriteLine("Record added successfully.");
        }

        // VIEW
        static void ViewRecords()
        {
            var records = Repository.LoadAll(filePath);

            Console.WriteLine("\n--- ACTIVE RECORDS ---");
            foreach (var r in records.Where(r => r.IsActive))
            {
                Console.WriteLine(r);
            }

            Console.Write("Search by Product Name (optional): ");
            string search = Console.ReadLine();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var filtered = records.Where(r => r.ProductName.Contains(search, StringComparison.OrdinalIgnoreCase));
                Console.WriteLine("\n--- SEARCH RESULTS ---");
                foreach (var r in filtered)
                    Console.WriteLine(r);
            }

            AuditLogger.Log("READ", "Viewed records");
        }

        // UPDATE
        static void UpdateRecord()
        {
            Console.Write("Enter Record ID: ");
            string id = Console.ReadLine();

            var records = Repository.LoadAll(filePath);
            var record = records.FirstOrDefault(r => r.RecordId == id);

            if (record == null)
            {
                Console.WriteLine("Record not found.");
                return;
            }

            Console.Write("New Quantity: ");
            record.Quantity = Validation.ToInt(Console.ReadLine());

            record.UpdatedAt = DateTime.Now;
            record.Checksum = ChecksumHelper.Generate(record);

            Repository.SaveAll(filePath, records);
            AuditLogger.Log("UPDATE", record.RecordId);

            Console.WriteLine("Record updated.");
        }

        // DELETE
        static void DeleteRecord(bool hardDelete)
        {
            Console.Write("Enter Record ID: ");
            string id = Console.ReadLine();

            var records = Repository.LoadAll(filePath);
            var record = records.FirstOrDefault(r => r.RecordId == id);

            if (record == null)
            {
                Console.WriteLine("Not found.");
                return;
            }

            if (hardDelete)
            {
                records.Remove(record);
                AuditLogger.Log("HARD DELETE", id);
            }
            else
            {
                record.IsActive = false;
                record.UpdatedAt = DateTime.Now;
                AuditLogger.Log("SOFT DELETE", id);
            }

            Repository.SaveAll(filePath, records);
            Console.WriteLine("Delete operation completed.");
        }
    }

    // MODEL

    class InventoryRecord
    {
        public string RecordId { get; set; }
        public string ProductName { get; set; }
        public string Category { get; set; }
        public int Quantity { get; set; }
        public string Supplier { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsActive { get; set; }
        public string Checksum { get; set; }

        public string Serialize()
        {
            return string.Join("|",
                RecordId,
                ProductName,
                Category,
                Quantity,
                Supplier,
                CreatedAt,
                UpdatedAt,
                IsActive,
                Checksum);
        }

        public static InventoryRecord Deserialize(string line)
        {
            var p = line.Split('|');
            if (p.Length < 9) return null;

            return new InventoryRecord
            {
                RecordId = p[0],
                ProductName = p[1],
                Category = p[2],
                Quantity = int.Parse(p[3]),
                Supplier = p[4],
                CreatedAt = DateTime.Parse(p[5]),
                UpdatedAt = DateTime.Parse(p[6]),
                IsActive = bool.Parse(p[7]),
                Checksum = p[8]
            };
        }

        public override string ToString()
        {
            return $"{RecordId} | {ProductName} | {Category} | Qty:{Quantity} | Supplier:{Supplier} | Active:{IsActive}";
        }
    }

    // VALIDATE

    static class Validation
    {
        public static bool IsValid(string name, string category, string supplier)
        {
            return !(string.IsNullOrWhiteSpace(name)
                || string.IsNullOrWhiteSpace(category)
                || string.IsNullOrWhiteSpace(supplier));
        }

        public static int ToInt(string input)
        {
            return int.TryParse(input, out int val) ? val : 0;
        }
    }

    // REPOSITORY

    static class Repository
    {
        public static List<InventoryRecord> LoadAll(string path)
        {
            if (!File.Exists(path)) return new List<InventoryRecord>();

            return File.ReadAllLines(path)
                .Select(InventoryRecord.Deserialize)
                .Where(r => r != null)
                .ToList();
        }

        public static void SaveAll(string path, List<InventoryRecord> records)
        {
            File.WriteAllLines(path, records.Select(r => r.Serialize()));
        }
    }

    // STORAGE

    static class Storage
    {
        public static void Initialize(string folder, string file, string audit)
        {
            if (!Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            if (!File.Exists(file))
                File.Create(file).Close();

            if (!File.Exists(audit))
                File.Create(audit).Close();
        }
    }

    // CHECKSUM
    static class ChecksumHelper
    {
        public static string Generate(InventoryRecord r)
        {
            string raw = r.RecordId + r.ProductName + r.Quantity + r.Supplier + r.UpdatedAt;
            using (SHA256 sha = SHA256.Create())
            {
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(raw)));
            }
        }
    }

    // AUDIT LOGGER
    static class AuditLogger
    {
        static string auditFile = Path.Combine("Data", "audit.log");

        public static void Log(string action, string detail)
        {
            string log = $"{DateTime.Now} | {action} | {detail}";
            File.AppendAllText(auditFile, log + Environment.NewLine);
        }
    }

    // REPORT
    static class ReportGenerator
    {
        public static void Generate(string path)
        {
            var records = Repository.LoadAll(path);

            int total = records.Count;
            int active = records.Count(r => r.IsActive);
            int inactive = total - active;
            int totalQty = records.Sum(r => r.Quantity);

            string report = $"""
            ===== INVENTORY REPORT =====
            Total Records: {total}
            Active: {active}
            Inactive: {inactive}
            Total Quantity: {totalQty}
            Generated: {DateTime.Now}
            """;

            string reportPath = Path.Combine("Data", "report.txt");
            File.WriteAllText(reportPath, report);

            AuditLogger.Log("REPORT", "Generated report");
            Console.WriteLine(report);
        }
    }
}

