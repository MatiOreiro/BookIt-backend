# Variables para correr la API contra el PostgreSQL local aislado (scripts/db-local.sh).
# El entorno "Local" evita que se cargue BookIt.API/.env, que apunta a la base compartida con producción.
export ASPNETCORE_ENVIRONMENT=Local DOTNET_ENVIRONMENT=Local
export ASPNETCORE_URLS=http://localhost:5062
export ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=55432;Database=bookit;Username=postgres"
export ConnectionStrings__LocalConnection=
export DATABASE_URL=
export JwtSettings__SecretKey=clave-solo-para-desarrollo-local-0123456789
export JwtSettings__Issuer=BookIt.API JwtSettings__Audience=BookIt.Client JwtSettings__ExpiresInMinutes=120
export Cors__AllowedOrigins__0=http://localhost:3000
