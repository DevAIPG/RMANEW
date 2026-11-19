using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Domain.Entities.M10
{
    public class RmaRole
    {
        public int Id { get; set; }
        public string? Description { get; set; }
        public ICollection<RmaUserRole> UserRoles { get; set; } = new List<RmaUserRole>();
    }
}
