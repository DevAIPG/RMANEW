using Microsoft.EntityFrameworkCore;
using Rma.Application.Interfaces;
using RMA.Domain.Entities.M10;
using RMA.Infrastructure.Persistence.Macola10;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Infrastructure.Repositories.Macola10
{
    internal class EmployeeRepository(Macola10DbContext m10Db) : IEmployeeRepository
    {
        public async Task<Employee?> GetByEmployeeIdAsync(int id)
        {
            return await m10Db.Employees
             .AsNoTracking()
             .FirstOrDefaultAsync(x => x.EmployeeId == id);
        }

        public async Task<Employee?> GetByUserNameAsync(string userName)
        {
            return await m10Db.Employees
             .AsNoTracking()
             .FirstOrDefaultAsync(x => x.UserName == userName);
        }
    }
}
