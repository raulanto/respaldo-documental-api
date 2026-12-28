FROM mcr.microsoft.com/mssql/server:2022-CU26-ubuntu-22.04

COPY Database/ /opt/db-init/
COPY docker/init-db.sh /usr/local/bin/init-db.sh

EXPOSE 1433

HEALTHCHECK --interval=10s --timeout=5s --start-period=30s --retries=12 \
  CMD SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -d "$MSSQL_DATABASE" -Q "IF NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class = 0 AND name = N'DockerInitializationComplete') THROW 51000, 'Database initialization incomplete', 1;"

ENTRYPOINT ["/bin/bash", "/usr/local/bin/init-db.sh"]
CMD ["/opt/mssql/bin/sqlservr"]
