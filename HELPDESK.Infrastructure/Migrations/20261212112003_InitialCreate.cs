using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HELPDESK.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261212112003_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AspNetRoles",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                NormalizedName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUsers",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                Nombre = table.Column<string>(type: "TEXT", nullable: false),
                Apellidos = table.Column<string>(type: "TEXT", nullable: false),
                FechaAlta = table.Column<DateTime>(type: "TEXT", nullable: false),
                Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                NormalizedUserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                NormalizedEmail = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                EmailConfirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                PasswordHash = table.Column<string>(type: "TEXT", nullable: true),
                SecurityStamp = table.Column<string>(type: "TEXT", nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "TEXT", nullable: true),
                PhoneNumber = table.Column<string>(type: "TEXT", nullable: true),
                PhoneNumberConfirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                TwoFactorEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                LockoutEnd = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                LockoutEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                AccessFailedCount = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUsers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Categorias",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                Descripcion = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                Activa = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Categorias", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetRoleClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                RoleId = table.Column<string>(type: "TEXT", nullable: false),
                ClaimType = table.Column<string>(type: "TEXT", nullable: true),
                ClaimValue = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                UserId = table.Column<string>(type: "TEXT", nullable: false),
                ClaimType = table.Column<string>(type: "TEXT", nullable: true),
                ClaimValue = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserLogins",
            columns: table => new
            {
                LoginProvider = table.Column<string>(type: "TEXT", nullable: false),
                ProviderKey = table.Column<string>(type: "TEXT", nullable: false),
                ProviderDisplayName = table.Column<string>(type: "TEXT", nullable: true),
                UserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                table.ForeignKey(
                    name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserRoles",
            columns: table => new
            {
                UserId = table.Column<string>(type: "TEXT", nullable: false),
                RoleId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserTokens",
            columns: table => new
            {
                UserId = table.Column<string>(type: "TEXT", nullable: false),
                LoginProvider = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Value = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                table.ForeignKey(
                    name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RegistrosAuditoria",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                UsuarioId = table.Column<string>(type: "TEXT", nullable: true),
                Accion = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                ElementoAfectado = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                IdentificadorElemento = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                Detalles = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                FechaAccion = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RegistrosAuditoria", x => x.Id);
                table.ForeignKey(
                    name: "FK_RegistrosAuditoria_AspNetUsers_UsuarioId",
                    column: x => x.UsuarioId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Incidencias",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Numero = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                Asunto = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                Descripcion = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                SolicitanteId = table.Column<string>(type: "TEXT", nullable: false),
                CategoriaId = table.Column<int>(type: "INTEGER", nullable: true),
                Estado = table.Column<int>(type: "INTEGER", nullable: false),
                Prioridad = table.Column<int>(type: "INTEGER", nullable: false),
                FechaCreacion = table.Column<DateTime>(type: "TEXT", nullable: false),
                FechaActualizacion = table.Column<DateTime>(type: "TEXT", nullable: false),
                FechaResolucion = table.Column<DateTime>(type: "TEXT", nullable: true),
                FechaCierre = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Incidencias", x => x.Id);
                table.ForeignKey(
                    name: "FK_Incidencias_AspNetUsers_SolicitanteId",
                    column: x => x.SolicitanteId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Incidencias_Categorias_CategoriaId",
                    column: x => x.CategoriaId,
                    principalTable: "Categorias",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Adjuntos",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                IncidenciaId = table.Column<int>(type: "INTEGER", nullable: false),
                UsuarioId = table.Column<string>(type: "TEXT", nullable: false),
                NombreArchivo = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                RutaAlmacenamiento = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                TipoContenido = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                Tamano = table.Column<long>(type: "INTEGER", nullable: false),
                FechaSubida = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Adjuntos", x => x.Id);
                table.ForeignKey(
                    name: "FK_Adjuntos_AspNetUsers_UsuarioId",
                    column: x => x.UsuarioId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Adjuntos_Incidencias_IncidenciaId",
                    column: x => x.IncidenciaId,
                    principalTable: "Incidencias",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Comentarios",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                IncidenciaId = table.Column<int>(type: "INTEGER", nullable: false),
                UsuarioId = table.Column<string>(type: "TEXT", nullable: false),
                Tipo = table.Column<int>(type: "INTEGER", nullable: false),
                Contenido = table.Column<string>(type: "TEXT", maxLength: 5000, nullable: false),
                FechaCreacion = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Comentarios", x => x.Id);
                table.ForeignKey(
                    name: "FK_Comentarios_AspNetUsers_UsuarioId",
                    column: x => x.UsuarioId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Comentarios_Incidencias_IncidenciaId",
                    column: x => x.IncidenciaId,
                    principalTable: "Incidencias",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "HistorialAsignaciones",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                IncidenciaId = table.Column<int>(type: "INTEGER", nullable: false),
                TecnicoAnteriorId = table.Column<string>(type: "TEXT", nullable: true),
                TecnicoNuevoId = table.Column<string>(type: "TEXT", nullable: false),
                ResponsableId = table.Column<string>(type: "TEXT", nullable: false),
                Motivo = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                FechaAsignacion = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HistorialAsignaciones", x => x.Id);
                table.ForeignKey(
                    name: "FK_HistorialAsignaciones_AspNetUsers_ResponsableId",
                    column: x => x.ResponsableId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_HistorialAsignaciones_AspNetUsers_TecnicoAnteriorId",
                    column: x => x.TecnicoAnteriorId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_HistorialAsignaciones_AspNetUsers_TecnicoNuevoId",
                    column: x => x.TecnicoNuevoId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_HistorialAsignaciones_Incidencias_IncidenciaId",
                    column: x => x.IncidenciaId,
                    principalTable: "Incidencias",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "HistorialEstados",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                IncidenciaId = table.Column<int>(type: "INTEGER", nullable: false),
                EstadoAnterior = table.Column<int>(type: "INTEGER", nullable: true),
                EstadoNuevo = table.Column<int>(type: "INTEGER", nullable: false),
                UsuarioId = table.Column<string>(type: "TEXT", nullable: true),
                Motivo = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                FechaCambio = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HistorialEstados", x => x.Id);
                table.ForeignKey(
                    name: "FK_HistorialEstados_AspNetUsers_UsuarioId",
                    column: x => x.UsuarioId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_HistorialEstados_Incidencias_IncidenciaId",
                    column: x => x.IncidenciaId,
                    principalTable: "Incidencias",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Notificaciones",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                UsuarioId = table.Column<string>(type: "TEXT", nullable: false),
                IncidenciaId = table.Column<int>(type: "INTEGER", nullable: true),
                Titulo = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                Mensaje = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                Tipo = table.Column<int>(type: "INTEGER", nullable: false),
                FechaCreacion = table.Column<DateTime>(type: "TEXT", nullable: false),
                FechaLectura = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Notificaciones", x => x.Id);
                table.ForeignKey(
                    name: "FK_Notificaciones_AspNetUsers_UsuarioId",
                    column: x => x.UsuarioId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Notificaciones_Incidencias_IncidenciaId",
                    column: x => x.IncidenciaId,
                    principalTable: "Incidencias",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ParticipantesIncidencia",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                IncidenciaId = table.Column<int>(type: "INTEGER", nullable: false),
                UsuarioId = table.Column<string>(type: "TEXT", nullable: false),
                Tipo = table.Column<int>(type: "INTEGER", nullable: false),
                FechaIncorporacion = table.Column<DateTime>(type: "TEXT", nullable: false),
                FechaFin = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ParticipantesIncidencia", x => x.Id);
                table.ForeignKey(
                    name: "FK_ParticipantesIncidencia_AspNetUsers_UsuarioId",
                    column: x => x.UsuarioId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ParticipantesIncidencia_Incidencias_IncidenciaId",
                    column: x => x.IncidenciaId,
                    principalTable: "Incidencias",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SolicitudesAutoasignacion",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                IncidenciaId = table.Column<int>(type: "INTEGER", nullable: false),
                TecnicoId = table.Column<string>(type: "TEXT", nullable: false),
                Estado = table.Column<int>(type: "INTEGER", nullable: false),
                ResponsableId = table.Column<string>(type: "TEXT", nullable: true),
                FechaSolicitud = table.Column<DateTime>(type: "TEXT", nullable: false),
                FechaDecision = table.Column<DateTime>(type: "TEXT", nullable: true),
                MotivoDecision = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SolicitudesAutoasignacion", x => x.Id);
                table.ForeignKey(
                    name: "FK_SolicitudesAutoasignacion_AspNetUsers_ResponsableId",
                    column: x => x.ResponsableId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SolicitudesAutoasignacion_AspNetUsers_TecnicoId",
                    column: x => x.TecnicoId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SolicitudesAutoasignacion_Incidencias_IncidenciaId",
                    column: x => x.IncidenciaId,
                    principalTable: "Incidencias",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SolicitudesConfirmacion",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                IncidenciaId = table.Column<int>(type: "INTEGER", nullable: false),
                SolicitadaPorId = table.Column<string>(type: "TEXT", nullable: false),
                Estado = table.Column<int>(type: "INTEGER", nullable: false),
                FechaSolicitud = table.Column<DateTime>(type: "TEXT", nullable: false),
                FechaLimite = table.Column<DateTime>(type: "TEXT", nullable: false),
                FechaRespuesta = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SolicitudesConfirmacion", x => x.Id);
                table.ForeignKey(
                    name: "FK_SolicitudesConfirmacion_AspNetUsers_SolicitadaPorId",
                    column: x => x.SolicitadaPorId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SolicitudesConfirmacion_Incidencias_IncidenciaId",
                    column: x => x.IncidenciaId,
                    principalTable: "Incidencias",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Adjuntos_IncidenciaId",
            table: "Adjuntos",
            column: "IncidenciaId");

        migrationBuilder.CreateIndex(
            name: "IX_Adjuntos_UsuarioId",
            table: "Adjuntos",
            column: "UsuarioId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetRoleClaims_RoleId",
            table: "AspNetRoleClaims",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "RoleNameIndex",
            table: "AspNetRoles",
            column: "NormalizedName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserClaims_UserId",
            table: "AspNetUserClaims",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserLogins_UserId",
            table: "AspNetUserLogins",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserRoles_RoleId",
            table: "AspNetUserRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "AspNetUsers",
            column: "NormalizedEmail");

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            table: "AspNetUsers",
            column: "NormalizedUserName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Categorias_Nombre",
            table: "Categorias",
            column: "Nombre",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Comentarios_IncidenciaId_FechaCreacion",
            table: "Comentarios",
            columns: new[] { "IncidenciaId", "FechaCreacion" });

        migrationBuilder.CreateIndex(
            name: "IX_Comentarios_UsuarioId",
            table: "Comentarios",
            column: "UsuarioId");

        migrationBuilder.CreateIndex(
            name: "IX_HistorialAsignaciones_IncidenciaId_FechaAsignacion",
            table: "HistorialAsignaciones",
            columns: new[] { "IncidenciaId", "FechaAsignacion" });

        migrationBuilder.CreateIndex(
            name: "IX_HistorialAsignaciones_ResponsableId",
            table: "HistorialAsignaciones",
            column: "ResponsableId");

        migrationBuilder.CreateIndex(
            name: "IX_HistorialAsignaciones_TecnicoAnteriorId",
            table: "HistorialAsignaciones",
            column: "TecnicoAnteriorId");

        migrationBuilder.CreateIndex(
            name: "IX_HistorialAsignaciones_TecnicoNuevoId",
            table: "HistorialAsignaciones",
            column: "TecnicoNuevoId");

        migrationBuilder.CreateIndex(
            name: "IX_HistorialEstados_IncidenciaId_FechaCambio",
            table: "HistorialEstados",
            columns: new[] { "IncidenciaId", "FechaCambio" });

        migrationBuilder.CreateIndex(
            name: "IX_HistorialEstados_UsuarioId",
            table: "HistorialEstados",
            column: "UsuarioId");

        migrationBuilder.CreateIndex(
            name: "IX_Incidencias_CategoriaId",
            table: "Incidencias",
            column: "CategoriaId");

        migrationBuilder.CreateIndex(
            name: "IX_Incidencias_Numero",
            table: "Incidencias",
            column: "Numero",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Incidencias_SolicitanteId",
            table: "Incidencias",
            column: "SolicitanteId");

        migrationBuilder.CreateIndex(
            name: "IX_Notificaciones_IncidenciaId",
            table: "Notificaciones",
            column: "IncidenciaId");

        migrationBuilder.CreateIndex(
            name: "IX_Notificaciones_UsuarioId_FechaCreacion",
            table: "Notificaciones",
            columns: new[] { "UsuarioId", "FechaCreacion" });

        migrationBuilder.CreateIndex(
            name: "IX_ParticipantesIncidencia_IncidenciaId",
            table: "ParticipantesIncidencia",
            column: "IncidenciaId");

        migrationBuilder.CreateIndex(
            name: "IX_ParticipantesIncidencia_IncidenciaId_UsuarioId",
            table: "ParticipantesIncidencia",
            columns: new[] { "IncidenciaId", "UsuarioId" });

        migrationBuilder.CreateIndex(
            name: "IX_ParticipantesIncidencia_UsuarioId",
            table: "ParticipantesIncidencia",
            column: "UsuarioId");

        migrationBuilder.CreateIndex(
            name: "IX_RegistrosAuditoria_FechaAccion",
            table: "RegistrosAuditoria",
            column: "FechaAccion");

        migrationBuilder.CreateIndex(
            name: "IX_RegistrosAuditoria_UsuarioId",
            table: "RegistrosAuditoria",
            column: "UsuarioId");

        migrationBuilder.CreateIndex(
            name: "IX_SolicitudesAutoasignacion_IncidenciaId_TecnicoId",
            table: "SolicitudesAutoasignacion",
            columns: new[] { "IncidenciaId", "TecnicoId" });

        migrationBuilder.CreateIndex(
            name: "IX_SolicitudesAutoasignacion_ResponsableId",
            table: "SolicitudesAutoasignacion",
            column: "ResponsableId");

        migrationBuilder.CreateIndex(
            name: "IX_SolicitudesAutoasignacion_TecnicoId",
            table: "SolicitudesAutoasignacion",
            column: "TecnicoId");

        migrationBuilder.CreateIndex(
            name: "IX_SolicitudesConfirmacion_IncidenciaId_FechaSolicitud",
            table: "SolicitudesConfirmacion",
            columns: new[] { "IncidenciaId", "FechaSolicitud" });

        migrationBuilder.CreateIndex(
            name: "IX_SolicitudesConfirmacion_SolicitadaPorId",
            table: "SolicitudesConfirmacion",
            column: "SolicitadaPorId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Adjuntos");

        migrationBuilder.DropTable(
            name: "AspNetRoleClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserLogins");

        migrationBuilder.DropTable(
            name: "AspNetUserRoles");

        migrationBuilder.DropTable(
            name: "AspNetUserTokens");

        migrationBuilder.DropTable(
            name: "Comentarios");

        migrationBuilder.DropTable(
            name: "HistorialAsignaciones");

        migrationBuilder.DropTable(
            name: "HistorialEstados");

        migrationBuilder.DropTable(
            name: "Notificaciones");

        migrationBuilder.DropTable(
            name: "ParticipantesIncidencia");

        migrationBuilder.DropTable(
            name: "RegistrosAuditoria");

        migrationBuilder.DropTable(
            name: "SolicitudesAutoasignacion");

        migrationBuilder.DropTable(
            name: "SolicitudesConfirmacion");

        migrationBuilder.DropTable(
            name: "AspNetRoles");

        migrationBuilder.DropTable(
            name: "Incidencias");

        migrationBuilder.DropTable(
            name: "AspNetUsers");

        migrationBuilder.DropTable(
            name: "Categorias");
    }
}
