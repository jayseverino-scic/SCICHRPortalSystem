using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SCICHRPortal.Repository.Migrations
{
    /// <inheritdoc />
    public partial class LinkAttendanceRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_EmployeeDailyAttendanceComputation",
                table: "EmployeeDailyAttendanceComputation");

            migrationBuilder.AddColumn<string>(
                name: "AttendanceRequestData",
                table: "EmployeeTimeLog",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AttendanceRequestsPending",
                table: "EmployeeTimeLog",
                type: "boolean",
                nullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "TimeOut",
                table: "EmployeeDailyAttendanceComputation",
                type: "timestamp without time zone",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "timestamp without time zone");

            migrationBuilder.AlterColumn<DateTime>(
                name: "TimeIn",
                table: "EmployeeDailyAttendanceComputation",
                type: "timestamp without time zone",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "timestamp without time zone");

            migrationBuilder.AlterColumn<double>(
                name: "ShiftUndertime",
                table: "EmployeeDailyAttendanceComputation",
                type: "double precision",
                nullable: true,
                oldClrType: typeof(double),
                oldType: "double precision");

            migrationBuilder.AlterColumn<double>(
                name: "ShiftLate",
                table: "EmployeeDailyAttendanceComputation",
                type: "double precision",
                nullable: true,
                oldClrType: typeof(double),
                oldType: "double precision");

            migrationBuilder.AlterColumn<int>(
                name: "TimeLogId",
                table: "EmployeeDailyAttendanceComputation",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<long>(
                name: "ComputationId",
                table: "EmployeeDailyAttendanceComputation",
                type: "bigint",
                nullable: false,
                defaultValue: 0L)
                .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn);

            migrationBuilder.AddColumn<string>(
                name: "AttendanceRequestData",
                table: "EmployeeDailyAttendanceComputation",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FiledOvertimeRequestCount",
                table: "EmployeeDailyAttendanceComputation",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<double>(
                name: "LeaveHours",
                table: "EmployeeDailyAttendanceComputation",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "OfficialBusinessHours",
                table: "EmployeeDailyAttendanceComputation",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "UncoveredHours",
                table: "EmployeeDailyAttendanceComputation",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddPrimaryKey(
                name: "PK_EmployeeDailyAttendanceComputation",
                table: "EmployeeDailyAttendanceComputation",
                column: "ComputationId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeDailyAttendanceComputation_ProjectId_AttendanceDat~1",
                table: "EmployeeDailyAttendanceComputation",
                columns: new[] { "ProjectId", "AttendanceDate", "EmployeeId", "ShiftStart", "ShiftEnd" },
                unique: true,
                filter: "\"TimeLogId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeDailyAttendanceComputation_ProjectId_AttendanceDate~",
                table: "EmployeeDailyAttendanceComputation",
                columns: new[] { "ProjectId", "AttendanceDate", "TimeLogId" },
                unique: true,
                filter: "\"TimeLogId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "EmployeeDailyAttendanceComputation"
                        WHERE "TimeLogId" IS NULL OR "TimeIn" IS NULL OR "TimeOut" IS NULL) THEN
                        RAISE EXCEPTION 'Attendance rows with missing time logs or punches must be backed up and reconciled before rollback.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropPrimaryKey(
                name: "PK_EmployeeDailyAttendanceComputation",
                table: "EmployeeDailyAttendanceComputation");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeDailyAttendanceComputation_ProjectId_AttendanceDat~1",
                table: "EmployeeDailyAttendanceComputation");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeDailyAttendanceComputation_ProjectId_AttendanceDate~",
                table: "EmployeeDailyAttendanceComputation");

            migrationBuilder.DropColumn(
                name: "AttendanceRequestData",
                table: "EmployeeTimeLog");

            migrationBuilder.DropColumn(
                name: "AttendanceRequestsPending",
                table: "EmployeeTimeLog");

            migrationBuilder.DropColumn(
                name: "ComputationId",
                table: "EmployeeDailyAttendanceComputation");

            migrationBuilder.DropColumn(
                name: "AttendanceRequestData",
                table: "EmployeeDailyAttendanceComputation");

            migrationBuilder.DropColumn(
                name: "FiledOvertimeRequestCount",
                table: "EmployeeDailyAttendanceComputation");

            migrationBuilder.DropColumn(
                name: "LeaveHours",
                table: "EmployeeDailyAttendanceComputation");

            migrationBuilder.DropColumn(
                name: "OfficialBusinessHours",
                table: "EmployeeDailyAttendanceComputation");

            migrationBuilder.DropColumn(
                name: "UncoveredHours",
                table: "EmployeeDailyAttendanceComputation");

            migrationBuilder.AlterColumn<DateTime>(
                name: "TimeOut",
                table: "EmployeeDailyAttendanceComputation",
                type: "timestamp without time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                oldClrType: typeof(DateTime),
                oldType: "timestamp without time zone",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "TimeLogId",
                table: "EmployeeDailyAttendanceComputation",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "TimeIn",
                table: "EmployeeDailyAttendanceComputation",
                type: "timestamp without time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                oldClrType: typeof(DateTime),
                oldType: "timestamp without time zone",
                oldNullable: true);

            migrationBuilder.AlterColumn<double>(
                name: "ShiftUndertime",
                table: "EmployeeDailyAttendanceComputation",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0,
                oldClrType: typeof(double),
                oldType: "double precision",
                oldNullable: true);

            migrationBuilder.AlterColumn<double>(
                name: "ShiftLate",
                table: "EmployeeDailyAttendanceComputation",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0,
                oldClrType: typeof(double),
                oldType: "double precision",
                oldNullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_EmployeeDailyAttendanceComputation",
                table: "EmployeeDailyAttendanceComputation",
                columns: new[] { "ProjectId", "AttendanceDate", "TimeLogId" });
        }
    }
}
