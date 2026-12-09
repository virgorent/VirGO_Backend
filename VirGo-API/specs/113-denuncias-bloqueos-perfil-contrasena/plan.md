# Plan — 113

1. **Aplicación:** `Safety/SafetyContracts.cs` (`Report`, `Block`, repositorios, catálogo) y `Auth/ChangePasswordHandler.cs`; `IUserRepository.UpdateProfileAsync`.
2. **Infraestructura:** repositorios Mongo y en memoria (`Safety/SafetyRepositories.cs`), registro en `DependencyInjection.AddSafety`, borrado en `MongoAccountEraser` e `InMemoryAccountEraser`.
3. **API:** `ReportsController`, `BlocksController` (`SafetyControllers.cs`), `PATCH users/me`, `POST auth/password/change`; bloqueo y `otherUserId` en `ConversationsController`.
4. **Datos:** `VirGo-Database` agrega `reports` y `blocks` (validadores, índices, demo); `db/schema` se regenera con `npm run db:export:api`.
5. **Pruebas:** `SafetyTests` (integración) y conteos de `SchemaTests`.
