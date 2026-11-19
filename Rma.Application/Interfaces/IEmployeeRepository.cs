using RMA.Domain.Entities.M10;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rma.Application.Interfaces
{
    public interface IEmployeeRepository
    {
        Task<Employee?> GetByEmployeeIdAsync(int id);
        Task<Employee?> GetByUserNameAsync(string userName);
    }
}
