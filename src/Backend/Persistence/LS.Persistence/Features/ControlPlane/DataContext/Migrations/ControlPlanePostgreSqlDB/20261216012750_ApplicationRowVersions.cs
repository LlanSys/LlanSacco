using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Features.ControlPlane.DataContext.Migrations.ControlPlanePostgreSqlDB
{
    /// <inheritdoc />
    public partial class ApplicationRowVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<byte[]>(
                name: "RowVersion",
                table: "Tenants",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0],
                oldClrType: typeof(byte[]),
                oldType: "bytea",
                oldRowVersion: true);

            migrationBuilder.AlterColumn<byte[]>(
                name: "RowVersion",
                table: "TenantModules",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0],
                oldClrType: typeof(byte[]),
                oldType: "bytea",
                oldRowVersion: true);

            migrationBuilder.AlterColumn<byte[]>(
                name: "RowVersion",
                table: "ImpersonationRecords",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0],
                oldClrType: typeof(byte[]),
                oldType: "bytea",
                oldRowVersion: true);

            migrationBuilder.AlterColumn<byte[]>(
                name: "RowVersion",
                table: "DeploymentStamps",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0],
                oldClrType: typeof(byte[]),
                oldType: "bytea",
                oldRowVersion: true);

            migrationBuilder.UpdateData(
                table: "DeploymentStamps",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-0000-7000-8000-000000000001"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10101"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10102"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10103"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10104"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10105"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10106"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10201"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10202"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10203"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10204"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10205"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10301"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10302"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10303"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10304"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10401"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10402"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10403"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10404"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10601"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10602"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10603"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10604"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10701"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10702"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10703"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10901"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10902"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10903"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10904"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11001"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11002"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11003"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11004"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11005"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11006"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11101"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11102"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11103"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10101"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10201"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10402"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10601"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10701"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10801"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10901"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c11001"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c11002"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c11003"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20102"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20103"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20104"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20107"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20110"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20111"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40101"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40102"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40103"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40104"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40105"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40106"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c50101"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c50102"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c60101"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c60102"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c70101"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c70102"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c70103"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d5f-7902-9430-1ce4ec5562c9"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-7191-a608-ae2202a6708a"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-71ea-bb31-1a70f75367d8"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-74bd-aa17-eeb1ba2ffbbc"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-7580-9ac2-4f9a9298c180"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-78ec-90da-6e691c73eac8"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-7c8d-91b5-e505e23f0d68"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-7d8e-939f-6c2960120723"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-7d98-a492-2aee5ad38552"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d64-7157-9414-0262f9f8d530"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d64-7399-8bc5-b0fb72d44f60"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d64-7425-a488-6ed6904e1fdb"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d64-778c-b95e-c79716ba6413"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d64-79bf-bdb1-7f4b0dd7ff85"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d64-7b09-913d-2e2aeb429c9f"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20929-f9a7-7156-a0dd-0d98c3d5a34a"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20929-f9ab-781c-8205-f7e45e20ff03"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20929-f9ab-7a9e-a2ab-2dc3066cc88b"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20929-f9ab-7b37-8add-a1468ed88e5e"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20ff5-7ec4-7113-a3ae-3c9c907935a7"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20ff5-7ec4-77ac-bce3-a53b71c84f75"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20ff5-7ec4-7cdb-8cc8-0cd7f7ecb4f3"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a229fb-a490-764e-88df-3a67106828d4"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a229fb-a490-7add-aea4-aac5ca5ef4bc"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a229fb-a490-7f30-8d75-2ab537a3c2b1"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a01"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a02"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0b01"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a254b2-e040-7376-93b3-8fdd2176fdf6"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a254b2-e043-7863-a2ce-3f5b7d738f32"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a254b2-e043-7d62-8d77-bbaa6cf66998"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a26899-de31-742e-b9f4-60fe10421f16"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a26899-de32-7500-88fe-9cfa74abad79"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a26f65-3e3a-7018-826e-16f07f739249"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a26f65-3e3d-7810-8baf-dcca0effcb9b"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a26f65-3e3f-7c05-91f6-46a0e3a3e975"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2f-7af9-a13b-0fee85f3cadb"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee18-76c1-88f1-7c3a49e84911"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7271-875d-5cd2007b0259"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-735c-87a0-5a78ce4b0d28"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-74e4-aae1-7cbf17b01e3d"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-74ed-9931-8062e8771de1"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7519-b991-33b48f519aaf"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-75e2-b3dd-f84b8bbb2f77"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-76b6-81b9-28012b223ffa"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-77bb-a55c-0e1016aec8f6"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7937-a549-a739d7f66987"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-79ab-8b02-d278626da34a"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7c31-be8f-0ee3847ad365"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7c99-81ba-c7aed5503da0"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7c9d-87b8-b9b886d48670"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7d56-a10d-3c6c550b3902"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7e53-b958-e9e20829a57c"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7f49-8ce2-e63681eb58d1"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7f4e-996e-346b76ce22b4"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7f53-9f75-cc59df62c239"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2bd10-4c1e-7a31-9f52-6d0b3e8a1c01"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2bd10-4c1e-7a31-9f52-6d0b3e8a1c02"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2d-762e-ad8b-e121c60693b3"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-7121-9b7f-e086ed74ca14"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-7185-9a30-00b71cc378dc"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-720c-99f3-4de724d9d728"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-7303-baec-e9ce6d614951"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-7889-9e73-b3b80992c511"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-78b5-9a87-be6d0a00259c"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-78f7-8537-4602a504f3f6"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-78f8-b8e8-04ea60ea38cd"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-7930-ac37-786b657effff"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-7ed6-aa6e-ce7a2dabdff7"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "TenantModules",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-0000-7000-8000-000000000002"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "TenantModules",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-0000-7000-8000-000000000003"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "TenantModules",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-0000-7000-8000-000000000004"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "TenantModules",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-0000-7000-8000-000000000005"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "Tenants",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-0000-7000-8000-000000000001"),
                column: "RowVersion",
                value: new byte[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<byte[]>(
                name: "RowVersion",
                table: "Tenants",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                oldClrType: typeof(byte[]),
                oldType: "bytea",
                oldDefaultValue: new byte[0]);

            migrationBuilder.AlterColumn<byte[]>(
                name: "RowVersion",
                table: "TenantModules",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                oldClrType: typeof(byte[]),
                oldType: "bytea",
                oldDefaultValue: new byte[0]);

            migrationBuilder.AlterColumn<byte[]>(
                name: "RowVersion",
                table: "ImpersonationRecords",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                oldClrType: typeof(byte[]),
                oldType: "bytea",
                oldDefaultValue: new byte[0]);

            migrationBuilder.AlterColumn<byte[]>(
                name: "RowVersion",
                table: "DeploymentStamps",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                oldClrType: typeof(byte[]),
                oldType: "bytea",
                oldDefaultValue: new byte[0]);
        }
    }
}
