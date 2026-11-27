using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Models
{
    public class LigneCommande
    {
        public int CodeArticle { get; set; }
        public string Designation { get; set; } = "";
        public decimal PrixUnitaire { get; set; }
        public int Quantite { get; set; }

        public decimal SousTotal => PrixUnitaire * Quantite;
    }
}
