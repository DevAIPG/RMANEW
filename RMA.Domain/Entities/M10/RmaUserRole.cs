using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Domain.Entities.M10
{
    public class RmaUserRole
    {
        public int Id { get; set; }

        public int EmployeeResId { get; set; }

        public int RmaRoleId { get; set; }

        public string? Location { get; set; }

        public bool IsActive { get; set; }

        public Employee Employee { get; set; } = null!;

        public RmaRole RmaRole { get; set; } = null!;
    }
}
