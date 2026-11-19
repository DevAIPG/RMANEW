using Microsoft.EntityFrameworkCore;
using RMA.Domain.Entities.M10;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Infrastructure.Persistence.Macola10
{
    public class Macola10DbContext(DbContextOptions<Macola10DbContext> options) : DbContext(options)
    {
        public DbSet<RmaRequest> RmaRequests { get; set; }
        public DbSet<RmaRequestAttachment> RmaRequestAttachments { get; set; }
        public DbSet<Employee> Employees { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(Macola10DbContext).Assembly);
        }
    }
}
