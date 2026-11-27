using System;
using System.Data.Entity.Infrastructure;
using System.Data.Entity.Validation;
using System.Data.SqlClient;
using System.Linq;
using Controllers.Exceptions;
using DataAccess;

namespace Controllers.Internal
{
    /// <summary>
    /// Enregistrement des modifications avec traduction des erreurs EF / SQL
    /// en messages compréhensibles par l'utilisateur.
    /// </summary>
    internal static class ContexteExtensions
    {
        internal static void Sauvegarder(this GestionCommandeEntities ctx)
        {
            try
            {
                ctx.SaveChanges();
            }
            catch (DbEntityValidationException ex)
            {
                var erreurs = ex.EntityValidationErrors
                    .SelectMany(e => e.ValidationErrors)
                    .Select(e => "- " + e.PropertyName + " : " + e.ErrorMessage);

                throw new DonneeInvalideException(
                    "Données invalides :\n" + string.Join("\n", erreurs), ex);
            }
            catch (DbUpdateException ex)
            {
                SqlException sql = TrouverSqlException(ex);

                if (sql != null && (sql.Number == 2627 || sql.Number == 2601))
                    throw new DoublonException("Cet enregistrement existe déjà.", ex);

                if (sql != null && sql.Number == 547)
                    throw new BusinessException(
                        "Opération refusée par la base de données : l'enregistrement est lié " +
                        "à d'autres données ou ne respecte pas une contrainte.\n" + sql.Message, ex);

                throw;
            }
        }

        private static SqlException TrouverSqlException(Exception ex)
        {
            for (Exception e = ex; e != null; e = e.InnerException)
            {
                if (e is SqlException sql)
                    return sql;
            }

            return null;
        }
    }
}
