using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookIt.API.Migrations
{
    /// <summary>
    /// Carga los rubros en Tags y le asigna uno a cada servicio según su nombre.
    /// </summary>
    public partial class SeedRubros : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Si ya había un tag con ese nombre (índice único), se usa ese.
            migrationBuilder.Sql("""
                INSERT INTO "Tags" ("Id", "Nombre", "FechaCreacion") VALUES
                    ('30000000-0000-0000-0000-000000000001', 'Animación', now()),
                    ('30000000-0000-0000-0000-000000000002', 'Catering', now()),
                    ('30000000-0000-0000-0000-000000000003', 'Decoración', now()),
                    ('30000000-0000-0000-0000-000000000004', 'Flores', now()),
                    ('30000000-0000-0000-0000-000000000005', 'Fotografía', now()),
                    ('30000000-0000-0000-0000-000000000006', 'Música', now()),
                    ('30000000-0000-0000-0000-000000000007', 'Pastelería', now()),
                    ('30000000-0000-0000-0000-000000000008', 'Seguridad', now()),
                    ('30000000-0000-0000-0000-000000000009', 'Sonido e iluminación', now()),
                    ('30000000-0000-0000-0000-000000000010', 'Transporte', now())
                ON CONFLICT ("Nombre") DO NOTHING;
                """);

            // Gana la primera regla que coincide. No toca salones ni servicios que ya tenían un tag.
            migrationBuilder.Sql("""
                INSERT INTO "ServiceTags" ("ServiceId", "TagId")
                SELECT DISTINCT ON (s."Id") s."Id", t."Id"
                FROM "Services" s
                JOIN (VALUES
                    (1, 'Catering', 'catering'),
                    (2, 'Pastelería', 'pasteler|reposter|torta'),
                    (3, 'Flores', 'florer'),
                    (4, 'Transporte', 'transporte|limusina|traslado'),
                    (5, 'Seguridad', 'seguridad|custodia'),
                    (6, 'Animación', 'animaci|show infantil'),
                    (7, 'Fotografía', 'foto|estudio luz|click'),
                    (8, 'Sonido e iluminación', 'sonido|iluminaci|audio'),
                    (9, 'Decoración', 'decorac|deco |ambientac'),
                    (10, 'Música', '^dj |orquesta|banda')
                ) AS r(orden, rubro, patron) ON s."Nombre" ~* r.patron
                JOIN "Tags" t ON t."Nombre" = r.rubro
                WHERE s."TipoServicio" !~* 'sal[oóÓ]n'
                  AND NOT EXISTS (SELECT 1 FROM "ServiceTags" st WHERE st."ServiceId" = s."Id")
                ORDER BY s."Id", r.orden;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Las asignaciones se borran en cascada.
            migrationBuilder.Sql("""
                DELETE FROM "Tags" WHERE "Id"::text LIKE '30000000-0000-0000-0000-0000000000__';
                """);
        }
    }
}
