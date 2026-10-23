using RMA.Domain.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Domain.Entities.Internal
{
    public class Approver
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Email { get; set; }
        public Location Location { get; set; }
        public Position Position { get; set; }
    }
}
