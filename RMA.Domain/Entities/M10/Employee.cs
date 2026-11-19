using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Domain.Entities.M10
{
    public class Employee
    {
        public int Id { get; set; }

        public int EmployeeId { get; set; }

        public string? FullName { get; set; }

        public string? LastName { get; set; }

        public string? FirstName { get; set; }

        public string? EmailAddress { get; set; }
        public string? UserName { get; set; }
        public RmaUserRole? UserRole { get; set; } = null;
    }
}
