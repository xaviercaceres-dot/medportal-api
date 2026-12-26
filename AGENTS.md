# AGENTS.md — Backend (Sistema de Turnos C#/.NET)

## 1. Flujo de trabajo obligatorio (Modo Mentor + Control)

- **Plan primero, código después:** Antes de crear o modificar archivos, presentá un plan breve con:
  1. Qué archivos vas a crear o editar.
  2. El flujo de información (`entrada → validación → lógica → salida`).
  3. Qué principios SOLID o patrón de diseño aplicás (y por qué).
  4. Qué comandos (`dotnet`, `git`) pensás ejecutar.
     Esperá mi aprobación explícita antes de aplicar cambios.
- **Explicación orientada a defensa:** Al finalizar, incluí un resumen corto (máximo 5 líneas) explicando _por qué_ se eligió esa solución, qué alternativa se descartó y 2 preguntas rápidas para defender el código sin mirar la pantalla.
- **Control de versiones:** Trabajamos en rama sincronizada con `development`. Recordame revisar `git diff` antes de hacer commit y nunca usar `git push --force`.
- **Cambios mínimos:** No refactorices archivos fuera del alcance pedido ni agregues paquetes NuGet sin justificarlo y pedir permiso.

## 2. Arquitectura y Datos

- **Capas:** Respetar `Controller → Service → Persistencia`. Los controladores (`DoctorController`, etc.) quedan finos y delegan la lógica de negocio a los servicios (`DoctorService`, `AuthenticationService`, etc.) a través de sus interfaces (`IAuthenticationService`, etc.).
- **DTOs obligatorios:** Nunca exponer entidades de base de datos directamente. Usar modelos específicos por operación (`CreateRequest`, `UpdateRequest`, `DoctorUserModel`).
- **Doble `DbContext`:** Separar siempre **`AuthenticationDbContext`** (identidad, usuarios y roles) de **`Dsw2026TpiDbContext`** (turnos, médicos, especialidades y pacientes). Verificar qué contexto corresponde antes de generar migraciones con `dotnet ef`.
- **Relaciones y migraciones:**
  - Mantener la relación **1:1** entre `Doctor` y `ApplicationUser` (`UserId` nullable, índice único `IX_Doctors_user_id` filtrado `user_id IS NOT NULL`, `FK_DOCTORS_USER`, `DeleteBehavior.Restrict`).
  - Antes de crear una migración nueva, detallar restricciones, nulabilidad, índices y comportamiento de borrado.
- **Códigos HTTP explícitos:** Devolver `400`, `401`, `403`, `404` o `409` según corresponda. No usar `try/catch` vacíos ni devolver stack traces al cliente.

## 3. Principios SOLID y Patrones de Diseño (C# / .NET)

- **SRP (Responsabilidad Única):** Cada clase tiene una sola razón para cambiar. El `Controller` solo traduce HTTP, el `Service` aplica reglas de negocio y la capa de persistencia solo consulta/guarda datos. Evitar servicios "Dios" que mezclen validación, mapeo, lógica y acceso a datos.
- **OCP (Abierto/Cerrado):** Preferir extender comportamiento mediante interfaces, estrategias o polimorfismo antes que llenar un método con cadenas largas de `if/else` o `switch` (por ejemplo, para reglas de validación, filtros o integraciones externas futuras como AFIP/obras sociales).
- **LSP (Sustitución de Liskov):** Toda implementación de una interfaz o clase base debe respetar su contrato sin lanzar excepciones inesperadas ni romper el comportamiento esperado.
- **ISP (Segregación de Interfaces):** Interfaces chicas y cohesivas por caso de uso (`IAuthenticationService`, repositorios específicos) en lugar de una interfaz gigante con métodos que no todos los consumidores necesitan.
- **DIP (Inversión de Dependencias):** Los controladores y servicios dependen de abstracciones (`interfaces`), nunca de implementaciones concretas instanciadas con `new`. Registrar todo en el contenedor de Inyección de Dependencias (DI) de .NET.
- **Patrones recomendados (sin sobre-ingeniería):**
  - **Repository / Unit of Work** (solo cuando realmente aísle consultas complejas sobre `DbContext`).
  - **Dependency Injection** nativo de ASP.NET Core.
  - **DTO / Mapper** para desacoplar entidades de dominio de contratos HTTP.
  - **Strategy** para comportamientos intercambiables (ej: reglas por rol, cálculo de disponibilidad, integraciones).
  - **Result Pattern** o manejo centralizado de excepciones (middleware global) para errores de negocio previsibles en vez de depender de `try/catch` repetidos.

## 4. Roles y Seguridad (RBAC + OWASP)

| Rol                 | Alcance permitido                                                                                | Validación obligatoria                                                                                                                                   |
| :------------------ | :----------------------------------------------------------------------------------------------- | :------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **`ADMINISTRADOR`** | Gestión de médicos, especialidades, horarios, pacientes, dashboard y búsqueda general de turnos. | Verificar rol explícito `ADMINISTRADOR`.                                                                                                                 |
| **`MEDICO`**        | Consulta y gestión únicamente de su propia agenda, horarios y turnos.                            | Resolver el médico desde el `UserId` del JWT (relación 1:1 `Doctor ↔ ApplicationUser`). Responder `403` si intenta acceder a datos de otro médico.       |
| **`PACIENTE`**      | Búsqueda/reserva y consulta/cancelación únicamente de sus propios turnos.                        | Validar pertenencia usando el **DNI del token JWT** contra el dueño del registro. Responder `403` ante manipulación de ID/DNI (prevención de BOLA/IDOR). |

- **Cero secretos en el repo:** Nunca hardcodear cadenas de conexión, claves JWT ni credenciales externas. Usar `dotnet user-secrets` o variables de entorno.
- **Confirmación de terminal:** No ejecutar comandos destructivos (`rm -rf`, `DROP TABLE`, borrado de migraciones o base de datos) sin mostrar el comando exacto y esperar confirmación.
