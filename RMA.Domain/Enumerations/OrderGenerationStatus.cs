using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Domain.Enumerations
{
    public enum OrderGenerationStatus
    {
        None = 0,
        AwaitingMaterial = 1,
        Available = 2,
        Generated = 3
    }
}
