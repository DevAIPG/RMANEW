using Microsoft.EntityFrameworkCore;
using RMA.Domain.Entities.Macola;
using RMA.Infrastructure.Persistence.Macola10;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Infrastructure.Persistence.Macola
{
    internal class MacolaDbContext(DbContextOptions<MacolaDbContext> options) : DbContext(options)
    {
        public DbSet<Customer> Customers { get; set; }
        public DbSet<OrderHeader> Orders { get; set; }
        public DbSet<RmaLine> RmaLines { get; set; }
        public DbSet<ExchangeRate> ExchangeRates { get; set; }
        public DbSet<InvoiceHistoryLine> InvoiceHistoryLines { get; set; }
        public DbSet<InventoryItem> InventoryItems { get; set; }
        public DbSet<ReturnCodeOption> ReturnCodeOptions { get; set; }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(MacolaDbContext).Assembly);
        }
    }
}
