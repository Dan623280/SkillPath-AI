using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Learning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialLearningSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "learning");

            migrationBuilder.CreateTable(
                name: "categories",
                schema: "learning",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    slug = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    icon = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_categories", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "courses",
                schema: "learning",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    teacher_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    slug = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    level = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    requirements = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: true),
                    icon = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    access_tier = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    is_indexed_in_catalog = table.Column<bool>(type: "boolean", nullable: false),
                    catalog_indexed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    published_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    published_by_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_courses", x => x.id);
                    table.ForeignKey(
                        name: "fk_courses_category_id",
                        column: x => x.category_id,
                        principalSchema: "learning",
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "enrollments",
                schema: "learning",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    enrolled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_enrollments", x => x.id);
                    table.ForeignKey(
                        name: "fk_enrollments_course_id",
                        column: x => x.course_id,
                        principalSchema: "learning",
                        principalTable: "courses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "modules",
                schema: "learning",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    order_index = table.Column<int>(type: "integer", nullable: false),
                    learning_objective = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    theory_summary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    doubts_guidance = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    self_explanation_prompt = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    challenge_statement = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: false),
                    evaluation_rubric = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: false),
                    feedback_guidelines = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    advancement_criteria = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_modules", x => x.id);
                    table.ForeignKey(
                        name: "fk_modules_course_id",
                        column: x => x.course_id,
                        principalSchema: "learning",
                        principalTable: "courses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "lessons",
                schema: "learning",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    module_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    learning_objective = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    theory_content = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: false),
                    code_example = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: true),
                    code_language = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    estimated_minutes = table.Column<int>(type: "integer", nullable: false),
                    order_index = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lessons", x => x.id);
                    table.ForeignKey(
                        name: "fk_lessons_module_id",
                        column: x => x.module_id,
                        principalSchema: "learning",
                        principalTable: "modules",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "resources",
                schema: "learning",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    content = table.Column<string>(type: "character varying(15000)", maxLength: 15000, nullable: true),
                    url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    order_index = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_resources", x => x.id);
                    table.ForeignKey(
                        name: "fk_resources_lesson_id",
                        column: x => x.lesson_id,
                        principalSchema: "learning",
                        principalTable: "lessons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_categories_is_active",
                schema: "learning",
                table: "categories",
                column: "is_active");

            migrationBuilder.CreateIndex(
                name: "ux_categories_slug",
                schema: "learning",
                table: "categories",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_courses_access_tier_status",
                schema: "learning",
                table: "courses",
                columns: new[] { "access_tier", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_courses_category_id",
                schema: "learning",
                table: "courses",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "ix_courses_status_catalog_indexed",
                schema: "learning",
                table: "courses",
                columns: new[] { "status", "is_indexed_in_catalog" });

            migrationBuilder.CreateIndex(
                name: "ix_courses_teacher_id",
                schema: "learning",
                table: "courses",
                column: "teacher_id");

            migrationBuilder.CreateIndex(
                name: "ux_courses_slug",
                schema: "learning",
                table: "courses",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_enrollments_course_id_status",
                schema: "learning",
                table: "enrollments",
                columns: new[] { "course_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_enrollments_user_id_course_id",
                schema: "learning",
                table: "enrollments",
                columns: new[] { "user_id", "course_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_lessons_module_id_order_index",
                schema: "learning",
                table: "lessons",
                columns: new[] { "module_id", "order_index" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_modules_course_id_order_index",
                schema: "learning",
                table: "modules",
                columns: new[] { "course_id", "order_index" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_resources_lesson_id_order_index",
                schema: "learning",
                table: "resources",
                columns: new[] { "lesson_id", "order_index" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "enrollments",
                schema: "learning");

            migrationBuilder.DropTable(
                name: "resources",
                schema: "learning");

            migrationBuilder.DropTable(
                name: "lessons",
                schema: "learning");

            migrationBuilder.DropTable(
                name: "modules",
                schema: "learning");

            migrationBuilder.DropTable(
                name: "courses",
                schema: "learning");

            migrationBuilder.DropTable(
                name: "categories",
                schema: "learning");
        }
    }
}
