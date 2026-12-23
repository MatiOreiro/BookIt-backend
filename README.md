# Bookit — Backend

API REST de **Bookit**, un marketplace para reservar salones de eventos y servicios complementarios en Uruguay.

Proyecto final (capstone) de la carrera **Analista en Tecnologías de la Información**, Universidad ORT Uruguay.

**API:** https://bookit-esakdnbffrdhh4aw.chilecentral-01.azurewebsites.net · **App:** https://orange-smoke-086ccd110.7.azurestaticapps.net

> El frontend está en otro repositorio: **[BookIt-frontend](https://github.com/MatiOreiro/BookIt-frontend)**.

## Contenido

- [Stack técnico](#stack-técnico)
- [Arquitectura](#arquitectura)
- [Modelo de dominio](#modelo-de-dominio)
- [Endpoints](#endpoints)
- [Seguridad](#seguridad)
- [Cómo correrlo localmente](#cómo-correrlo-localmente)
- [Variables de entorno](#variables-de-entorno)
- [Testing](#testing)
- [Despliegue](#despliegue)
- [Autores](#autores)

## Stack técnico

| Área | Tecnología |
|---|---|
| Framework | .NET 8, ASP.NET Core Web API |
| Persistencia | Entity Framework Core 8 (Code First) + Npgsql, PostgreSQL |
| Autenticación | JWT Bearer (HS256), contraseñas con BCrypt |
| Asistente de IA | API de Groq (modelo Llama 3.3 70B) |
| Testing | xUnit + `WebApplicationFactory` sobre un PostgreSQL real |
| Infraestructura | Azure App Service, Azure Database for PostgreSQL Flexible Server, GitHub Actions |

## Arquitectura

Arquitectura en capas dentro de un único proyecto (`BookIt.API`), con inyección de dependencias y una interfaz por servicio y repositorio:

```
BookIt.API/
├── Controllers/     # Endpoints HTTP
├── Services/        # Lógica de negocio
├── Repositories/    # Acceso a datos
├── Models/          # Entidades y reglas de dominio
├── DTOs/            # Contratos de entrada y salida
├── Data/            # ApplicationDbContext y datos iniciales
├── Migrations/      # Migraciones de EF Core
├── Middleware/      # Manejo global de excepciones
└── Infrastructure/  # Arranque: .env, cadena de conexión, migraciones y seed, hora de Uruguay
BookIt.Tests/        # Pruebas de integración
scripts/             # Base de datos y API locales para desarrollo
```

## Modelo de dominio

- **Usuarios y roles**: `usuario`, `vendedor` (proveedor), `operador` y `administrador`.
- **Servicios**: un servicio es un salón o un proveedor de un rubro (Música, Catering, Fotografía, etc.). Tiene rango de precios, dirección (departamento y barrio), días y horarios de atención, capacidad, categorías de evento y galería de imágenes. Los rubros se guardan como etiquetas (`/tags`). Un salón puede asociar otros servicios.
- **Visitas y reservas**: el cliente agenda una visita o pide una reserva. El servicio de disponibilidad rechaza los horarios fuera del horario de atención o ya ocupados. El proveedor confirma, y una visita se puede convertir en reserva.
- **Pagos**: cada reserva tiene un monto acordado y pagos asociados, de los que se calcula el saldo pendiente.
- **Reseñas**: calificación y comentario con fotos o videos.
- **Propuestas de evento**: el cliente arma un evento con un salón y varios servicios para una fecha y una cantidad de invitados. Puede compartirla por link, sumar colaboradores que piden acceso, verificar disponibilidad y reservarla completa. El estado (`Borrador`, `Solicitada`, `Confirmada`) sale de las reservas de sus elementos, así que nunca queda desincronizado.
- **Invitaciones**: una propuesta confirmada genera un link público. Cada invitado confirma si asiste, junto con sus acompañantes y sus restricciones alimentarias, y recibe un código para cambiar su respuesta. La invitación se pausa si el evento deja de estar confirmado y termina cuando pasa la fecha.

## Endpoints

La autenticación es con `Authorization: Bearer <token>`. Salvo que se indique otra cosa, las consultas son públicas y las escrituras requieren sesión.

| Recurso | Endpoints | Descripción |
|---|---|---|
| **Auth** | `POST /auth/register`, `/auth/register-vendor`, `/auth/login` | Registro de clientes y proveedores, login con JWT |
| **Users** | `GET /users` (admin), `/users/{id}`, `/users/me` · `POST /users/me/change-password` · `PUT /users/me/profile-image` | Perfil del usuario (todo requiere sesión) |
| **Services** | `GET /services`, `/active`, `/{id}`, `/search`, `/filter`, `/vendor/{vendorId}` · `POST`, `PUT /{id}`, `DELETE /{id}` | Alta, edición y baja de servicios, búsqueda y filtros |
| **Servicios asociados** | `GET`, `POST /services/{salonId}/servicios-asociados` · `DELETE /services/{salonId}/servicios-asociados/{serviceId}` | Servicios que ofrece un salón |
| **Asistente** | `POST /services/{id}/assistant/ask`, `POST /services/filters/generate` | Bookito responde preguntas sobre un servicio y convierte una descripción libre en filtros de búsqueda |
| **Visitas** | `POST /visitas` · `GET /visitas/mis-visitas`, `/visitas/service/{id}` · `POST /visitas/{id}/confirmar` · `DELETE /visitas/{id}` | Agenda de visitas |
| **Reservas** | `POST /reservas`, `/reservas/desde-visita/{id}`, `/reservas/{id}/confirmar` · `GET /reservas/mis-reservas`, `/reservas/service/{id}` · `PUT /reservas/{id}/financiero` · `DELETE /reservas/{id}` | Reservas, conversión desde una visita y datos financieros |
| **Pagos** | `POST /pagos` · `PUT /pagos/{id}` · `GET /pagos/reserva/{id}` | Pagos de una reserva |
| **Reseñas** | `POST /resenas` · `GET /resenas/service/{id}` | Reseñas y calificación |
| **Propuestas** | `POST /propuestas` · `GET /propuestas/mis-propuestas`, `/propuestas/{id}` · `PUT`, `DELETE /propuestas/{id}` · `POST`, `PUT`, `DELETE /propuestas/{id}/items[/{itemId}]` | Propuestas de evento y sus elementos |
| | `POST`, `DELETE /propuestas/{id}/link` · `GET /propuestas/compartida/{token}` (pública) · `POST /propuestas/compartida/{token}/solicitar-acceso` · `PUT`, `DELETE /propuestas/{id}/colaboradores/{userId}` | Compartir y colaboradores |
| | `POST /propuestas/{id}/verificar`, `/propuestas/{id}/reservar` · `DELETE /propuestas/{id}/items/{itemId}/solicitud` | Verificar disponibilidad y reservar la propuesta |
| | `GET`, `POST`, `PUT /propuestas/{id}/invitacion` · `DELETE /propuestas/{id}/invitacion/respuestas/{respuestaId}` | Invitación y lista de invitados (organizador) |
| **Invitaciones** | `GET /invitaciones/{token}` · `POST /invitaciones/{token}/apertura`, `/invitaciones/{token}/respuestas` · `GET`, `PUT /invitaciones/respuestas/{codigo}` | Lado público del invitado |
| **Catálogos** | `GET /departamentos`, `/departamentos/{id}/barrios`, `/event-categories`, `/tags` | Departamentos y barrios de Uruguay, categorías de evento y rubros |

## Seguridad

- JWT HS256 con validación de emisor, audiencia, firma y expiración (sin tolerancia de reloj). La clave debe tener al menos 32 bytes o la API no arranca.
- Contraseñas con hash BCrypt.
- Autorización por rol en los endpoints sensibles.
- Límite de pedidos por IP: 120 por minuto en general, 10 por minuto en autenticación y 15 por minuto en el asistente de IA. Al superarlo, la API responde `429`.
- CORS limitado a los orígenes configurados en `Cors:AllowedOrigins`.
- Middleware global que convierte las excepciones en respuestas de error uniformes.
- Las invitaciones públicas limitan la cantidad de personas por respuesta y de aperturas registradas por link.

## Cómo correrlo localmente

### Requisitos

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- PostgreSQL instalado localmente (se usan sus binarios, no hace falta crear una base a mano). Si no está en `C:\Program Files\PostgreSQL\18\bin`, definir `PG_BIN`.
- Bash (en Windows, Git Bash).

### Opción recomendada: base local aislada

```bash
git clone https://github.com/MatiOreiro/BookIt-backend.git
cd BookIt-backend

bash scripts/db-local.sh start   # PostgreSQL en 127.0.0.1:55432, datos en .localdb/
bash scripts/api-local.sh        # API en http://localhost:5062
```

`api-local.sh` usa el entorno `Local`, que no lee `BookIt.API/.env`, y trae una clave JWT de desarrollo. Para apagar la base:

```bash
bash scripts/db-local.sh stop
```

Para usar el asistente Bookito en local, exportar `GroqSettings__ApiKey` y `GroqSettings__Model` antes de correr `api-local.sh`.

### Contra la base compartida

> [!WARNING]
> La base de Azure es la misma para desarrollo y producción. Al arrancar, la API aplica las migraciones pendientes, así que correr una rama con migraciones nuevas **modifica producción**.

```bash
cp .env.example BookIt.API/.env   # completar con los datos reales
dotnet run --project BookIt.API --launch-profile http
```

En el entorno `Development`, la API carga `BookIt.API/.env` al iniciar.

### Al arrancar

En cada inicio, la API:

1. Aplica las migraciones pendientes de EF Core.
2. Crea las categorías de evento fijas que falten: Boda, Cumpleaños de XV, Cumpleaños, Evento corporativo, Bautismo, Graduación y Baile.

Los departamentos, los barrios de Montevideo y los rubros se cargan con las migraciones.

## Variables de entorno

| Variable | Obligatoria | Descripción |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | Sí | Cadena de conexión a PostgreSQL |
| `JwtSettings__SecretKey` | Sí | Clave para firmar los tokens, de 32 bytes o más |
| `JwtSettings__Issuer` | Sí | Emisor del token (`BookIt.API`) |
| `JwtSettings__Audience` | Sí | Audiencia del token (`BookIt.Client`) |
| `JwtSettings__ExpiresInMinutes` | No | Duración de la sesión, en minutos |
| `Cors__AllowedOrigins__0`, `__1`, … | Sí | Orígenes del frontend permitidos |
| `GroqSettings__ApiKey` | Para Bookito | Clave de la API de Groq |
| `GroqSettings__Model` | Para Bookito | Modelo de Groq, por ejemplo `llama-3.3-70b-versatile` |

En Azure App Service se cargan como Application Settings, con el mismo nombre.

## Testing

`BookIt.Tests` levanta la API real con `WebApplicationFactory` y la prueba contra el PostgreSQL local aislado. Cubre disponibilidad, propuestas (estados, edición, acceso, verificación y reserva), invitaciones (reglas, panel del organizador y lado público), rubros, el asistente y que el modelo de datos no tenga cambios sin migrar.

```bash
bash scripts/db-local.sh start
dotnet test BookIt.Tests
```

Además, el proyecto tiene 94 casos de prueba manuales (CP-01 a CP-94), documentados en una planilla aparte.

## Despliegue

Cada push a `main` dispara el workflow [main_bookit.yml](.github/workflows/main_bookit.yml): compila, publica en modo Release y despliega en **Azure App Service**. La base de datos es un **Azure Database for PostgreSQL Flexible Server**.

## Autores

- **Matías Oreiro** — [LinkedIn](https://www.linkedin.com/in/matiasoreiro/)
- **Matias Pietrafesa** — [LinkedIn](https://www.linkedin.com/in/matias-pietrafesa-47084b321/)
