using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Deljeni
{
    [Serializable]
    public class Sto
    {
        public int BrojStola { get; set; }

        public int BrojGostiju { get; set; }

        public string Status { get; set; }

        public List<Porudzbina> ListaPorudzbina { get; set; }

        public Sto()
        {
            ListaPorudzbina = new List<Porudzbina>();
            Status = "Slobodan";
        }

        public Sto(int brojStola, int brojGostiju)
        {
            BrojStola = brojStola;
            BrojGostiju = brojGostiju;
            Status = "Zauzet";

            ListaPorudzbina = new List<Porudzbina>();
        }

    }
}
