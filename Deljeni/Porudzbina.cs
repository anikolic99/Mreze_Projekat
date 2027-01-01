using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Deljeni
{
    [Serializable]
    public class Porudzbina
    {
        public string NazivArtikla { get; set; }

        public string Kategorija { get; set; }

        public double Cena { get; set; }

        public string Status { get; set; }

        public Porudzbina() {}

        public Porudzbina(
            string nazivArtikla,
            string kategorija,
            double cena)
        {
            NazivArtikla = nazivArtikla;
            Kategorija = kategorija;
            Cena = cena;
            Status = "U pripremi";
        }

        public override string ToString()
        {
            return NazivArtikla + " - " +
                   Kategorija + " - " +
                   Cena + " RSD - " +
                   Status;
        }
    }
}
