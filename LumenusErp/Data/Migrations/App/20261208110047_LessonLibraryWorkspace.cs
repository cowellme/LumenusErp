using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LumenusErp.Data.Migrations.App
{
    /// <inheritdoc />
    public partial class LessonLibraryWorkspace : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Archived",
                table: "EnglishLessons",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "LibraryFolderId",
                table: "EnglishLessons",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LibraryTagIds",
                table: "EnglishLessons",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "EnglishLessonLibraries",
                columns: table => new
                {
                    TeacherId = table.Column<string>(type: "text", nullable: false),
                    FoldersJson = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: false),
                    TagsJson = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EnglishLessonLibraries", x => x.TeacherId);
                    table.ForeignKey(
                        name: "FK_EnglishLessonLibraries_AspNetUsers_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EnglishLessonLibraries");

            migrationBuilder.DropColumn(
                name: "Archived",
                table: "EnglishLessons");

            migrationBuilder.DropColumn(
                name: "LibraryFolderId",
                table: "EnglishLessons");

            migrationBuilder.DropColumn(
                name: "LibraryTagIds",
                table: "EnglishLessons");
        }
    }
}
