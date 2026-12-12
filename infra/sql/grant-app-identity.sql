-- Makes the app's user-assigned managed identity a database user with the rights Polecat and
-- Wolverine need: read/write data, create their schema and tables at startup
-- (ApplyAllDatabaseChangesOnStartup), and execute what they create.
--
-- Run by .github/workflows/deploy.yml as the SQL server's Entra admin (the deploying identity),
-- with sqlcmd variables IdentityName and IdentityClientId. Idempotent: safe on every deploy.
--
-- WITH SID ... TYPE = E instead of FROM EXTERNAL PROVIDER: the SID of an Entra application or
-- managed identity is its client ID, so the user can be created without the SQL server looking
-- the name up in Microsoft Graph. FROM EXTERNAL PROVIDER, run by a service principal, would need
-- the server to have its own identity holding the Directory Readers role.
SET NOCOUNT ON;

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$(IdentityName)')
BEGIN
  DECLARE @sid nvarchar(64) =
    CONVERT(nvarchar(64), CONVERT(varbinary(16), CONVERT(uniqueidentifier, N'$(IdentityClientId)')), 1);
  DECLARE @sql nvarchar(max) =
    N'CREATE USER ' + QUOTENAME(N'$(IdentityName)') + N' WITH SID = ' + @sid + N', TYPE = E;';
  EXEC sys.sp_executesql @sql;
  PRINT N'Created database user $(IdentityName).';
END
ELSE
  PRINT N'Database user $(IdentityName) already exists.';

ALTER ROLE db_datareader ADD MEMBER [$(IdentityName)];
ALTER ROLE db_datawriter ADD MEMBER [$(IdentityName)];
ALTER ROLE db_ddladmin ADD MEMBER [$(IdentityName)];
GRANT EXECUTE TO [$(IdentityName)];
