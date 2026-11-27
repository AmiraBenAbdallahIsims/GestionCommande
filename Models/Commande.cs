using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Models
{
    public class Commande
    {
        public int NumeroCommande { get; set; }
        public int CodeClient { get; set; }
        public DateTime DateCommande { get; set; }
        public string AdresseLivraison { get; set; } = "";
    }
}
