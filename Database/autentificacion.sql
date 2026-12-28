IF SCHEMA_ID(N'autentificacion') IS NULL
    EXEC(N'CREATE SCHEMA autentificacion');
GO

create table autentificacion.AuditoriaRegistros
(
    Id                 int identity
        primary key,
    Entidad            varchar(100),
    EntidadId          varchar(50),
    Operacion          varchar(20),
    Data               varchar(max),
    UsuarioResponsable varchar(100),
    FechaEvento        datetime2 default getdate()
)
go

create table autentificacion.Permisos
(
    Id          int identity
        constraint PK_Permisos
            primary key,
    Nombre      nvarchar(100) not null
        constraint UQ_Permisos_Nombre
            unique,
    Descripcion nvarchar(250)
)
go

create table autentificacion.Roles
(
    Id            int identity
        constraint PK_Roles
            primary key,
    Nombre        nvarchar(100)                                    not null
        constraint UQ_Roles_Nombre
            unique,
    Descripcion   nvarchar(250),
    Activo        bit
        constraint DF_Roles_Activo default 1                       not null,
    FechaCreacion datetime2(0)
        constraint DF_Roles_FechaCreacion default sysutcdatetime() not null
)
go

create table autentificacion.Roles_Permisos
(
    RolId     int not null
        constraint FK_Roles_Permisos_Roles
            references autentificacion.Roles,
    PermisoId int not null
        constraint FK_Roles_Permisos_Permisos
            references autentificacion.Permisos,
    constraint PK_Roles_Permisos
        primary key (RolId, PermisoId)
)
go

create table autentificacion.Usuarios
(
    Id            int identity
        primary key,
    NombreUsuario varchar(50)                 not null
        constraint UQ_NombreUsuario
            unique,
    Correo        varchar(100)                not null
        constraint UQ_Correo
            unique,
    PasswordHash  varchar(255)                not null,
    Activo        bit       default 1         not null,
    FechaCreacion datetime2 default getdate() not null
)
go

create table autentificacion.RefreshTokens
(
    Id            int identity
        primary key,
    Token         varchar(512)                not null
        constraint UQ_RefreshTokens_Token
            unique,
    UsuarioId     int                         not null
        constraint FK_RefreshTokens_Usuarios
            references autentificacion.Usuarios
            on delete cascade,
    Expiracion    datetime2                   not null,
    Revocado      bit       default 0         not null,
    FechaCreacion datetime2 default getdate() not null
)
go

create index IX_RefreshTokens_UsuarioId
    on autentificacion.RefreshTokens (UsuarioId)
go

create table autentificacion.Usuarios_Roles
(
    UsuarioId int not null
        constraint FK_Usuarios_Roles_Usuarios
            references autentificacion.Usuarios,
    RolId     int not null
        constraint FK_Usuarios_Roles_Roles
            references autentificacion.Roles,
    constraint PK_Usuarios_Roles
        primary key (UsuarioId, RolId)
)
go
