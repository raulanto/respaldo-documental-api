#!/usr/bin/env bash
set -Eeuo pipefail

: "${MSSQL_SA_PASSWORD:?MSSQL_SA_PASSWORD es obligatorio}"
: "${MSSQL_DATABASE:?MSSQL_DATABASE es obligatorio}"

if [[ ! "$MSSQL_DATABASE" =~ ^[A-Za-z0-9_]+$ ]]; then
    echo "MSSQL_DATABASE solo puede contener letras, números y guion bajo." >&2
    exit 1
fi

sqlcmd=/opt/mssql-tools18/bin/sqlcmd
export SQLCMDPASSWORD="$MSSQL_SA_PASSWORD"

/opt/mssql/bin/permissions_check.sh "$@" &
sqlserver_pid=$!
trap 'kill -TERM "$sqlserver_pid" 2>/dev/null || true; wait "$sqlserver_pid" 2>/dev/null || true' TERM INT

ready=false
for ((attempt = 1; attempt <= 60; attempt++)); do
    if "$sqlcmd" -S localhost -U sa -C -b -Q "SELECT 1" >/dev/null 2>&1; then
        ready=true
        break
    fi

    if ! kill -0 "$sqlserver_pid" 2>/dev/null; then
        echo "SQL Server terminó antes de aceptar conexiones." >&2
        wait "$sqlserver_pid" || true
        exit 1
    fi

    sleep 2
done

if [[ "$ready" != true ]]; then
    echo "SQL Server no estuvo disponible después de 120 segundos." >&2
    kill -TERM "$sqlserver_pid" 2>/dev/null || true
    wait "$sqlserver_pid" 2>/dev/null || true
    exit 1
fi

database_exists=$("$sqlcmd" -S localhost -U sa -C -b -d master -h -1 -W \
    -Q "SET NOCOUNT ON; SELECT CASE WHEN DB_ID(N'$MSSQL_DATABASE') IS NULL THEN 0 ELSE 1 END")
database_exists=${database_exists//[[:space:]]/}

if [[ "$database_exists" == 1 ]]; then
    initialized=$("$sqlcmd" -S localhost -U sa -C -b -d "$MSSQL_DATABASE" -h -1 -W \
        -Q "SET NOCOUNT ON; SELECT CASE WHEN EXISTS (SELECT 1 FROM sys.extended_properties WHERE class = 0 AND name = N'DockerInitializationComplete') THEN 1 ELSE 0 END")
    initialized=${initialized//[[:space:]]/}

    if [[ "$initialized" != 1 ]]; then
        echo "La base $MSSQL_DATABASE ya existe, pero no tiene la marca de inicialización." >&2
        echo "Revisa los scripts y el volumen antes de volver a inicializarla." >&2
        exit 1
    fi

    echo "La base $MSSQL_DATABASE ya está inicializada."
else
    "$sqlcmd" -S localhost -U sa -C -b -d master -Q "CREATE DATABASE [$MSSQL_DATABASE]"

    for script in \
        autentificacion.sql \
        documentos.sql \
        documentos_categories_approval.sql \
        organization_catalogs.sql \
        documents_multiple_audiences.sql \
        blogs_permissions_seed.sql \
        document_versions_approval_groups.sql
    do
        echo "Aplicando /opt/db-init/$script"
        "$sqlcmd" -S localhost -U sa -C -b -d "$MSSQL_DATABASE" -i "/opt/db-init/$script"
    done

    "$sqlcmd" -S localhost -U sa -C -b -d "$MSSQL_DATABASE" \
        -Q "EXEC sys.sp_addextendedproperty @name=N'DockerInitializationComplete', @value=N'1'"
    echo "Base $MSSQL_DATABASE creada e inicializada."
fi

wait "$sqlserver_pid"
