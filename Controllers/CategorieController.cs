using System.Collections.Generic;
using System.Linq;
using Controllers.Securite;
using DataAccess;
using Models;

namespace Controllers
{
    /// <summary>
    /// Accès aux catégories d'articles (Entity Framework).
    /// </summary>
    public class CategorieController
    {
        public List<Categorie> GetAll()
        {
            Autorisation.ExigerUneDe(Permission.ProduitsConsulter, Permission.ProduitsGerer);

            using (var ctx = ContexteFactory.Creer())
            {
                return ctx.Categories
                    .AsNoTracking()
                    .OrderBy(c => c.Designation)
                    .ToList();
            }
        }
    }
}
