using System.Collections.Generic;
using System.Linq;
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
