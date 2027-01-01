using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Deljeni
{
    [Serializable]
    public class Osoblje
    {
        public string Tip { get; set; }

        public string Status { get; set; }

        public Osoblje() {}

        public Osoblje(string tip, string status)
        {
            Tip = tip;
            Status = status;
        }
    }
}
