using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Assessment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "assessment");

            migrationBuilder.CreateTable(
                name: "challenges",
                schema: "assessment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    module_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lesson_id = table.Column<Guid>(type: "uuid", nullable: true),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    instructions = table.Column<string>(type: "text", nullable: false),
                    objectives = table.Column<List<string>>(type: "text[]", nullable: false),
                    passing_score = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    evaluation_criteria = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_challenges", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "evaluations",
                schema: "assessment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    module_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lesson_id = table.Column<Guid>(type: "uuid", nullable: true),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    topic = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    passing_score = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    max_attempts = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_evaluations", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "feedback_entries",
                schema: "assessment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: true),
                    submission_id = table.Column<Guid>(type: "uuid", nullable: true),
                    understanding_check_id = table.Column<Guid>(type: "uuid", nullable: true),
                    understanding_check_response_id = table.Column<Guid>(type: "uuid", nullable: true),
                    strengths = table.Column<List<string>>(type: "text[]", nullable: false),
                    improvements = table.Column<List<string>>(type: "text[]", nullable: false),
                    next_steps = table.Column<List<string>>(type: "text[]", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_feedback_entries", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "lesson_progress",
                schema: "assessment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                    completed_at = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lesson_progress", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "module_completion_rules",
                schema: "assessment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    module_id = table.Column<Guid>(type: "uuid", nullable: false),
                    required_lesson_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    required_evaluation_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    minimum_score = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_module_completion_rules", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "module_completions",
                schema: "assessment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    module_id = table.Column<Guid>(type: "uuid", nullable: false),
                    completed_at = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_module_completions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "understanding_checks",
                schema: "assessment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    module_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lesson_id = table.Column<Guid>(type: "uuid", nullable: true),
                    prompt = table.Column<string>(type: "text", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_understanding_checks", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "submissions",
                schema: "assessment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    challenge_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    content = table.Column<string>(type: "text", nullable: true),
                    url = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    submitted_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    score = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    passed = table.Column<bool>(type: "boolean", nullable: true),
                    evaluator_comment = table.Column<string>(type: "text", nullable: true),
                    evaluated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    evaluated_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    criteria_scores = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_submissions", x => x.id);
                    table.ForeignKey(
                        name: "fk_submissions_challenges_challenge_id",
                        column: x => x.challenge_id,
                        principalSchema: "assessment",
                        principalTable: "challenges",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "attempts",
                schema: "assessment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    evaluation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt_number = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    submitted_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    score = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    earned_points = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    total_points = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    passed = table.Column<bool>(type: "boolean", nullable: true),
                    topics_to_reinforce = table.Column<List<string>>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_attempts", x => x.id);
                    table.ForeignKey(
                        name: "fk_attempts_evaluations_evaluation_id",
                        column: x => x.evaluation_id,
                        principalSchema: "assessment",
                        principalTable: "evaluations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "questions",
                schema: "assessment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    evaluation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    topic = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    points = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_questions", x => x.id);
                    table.ForeignKey(
                        name: "fk_questions_evaluations_evaluation_id",
                        column: x => x.evaluation_id,
                        principalSchema: "assessment",
                        principalTable: "evaluations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "understanding_check_responses",
                schema: "assessment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    understanding_check_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    response_text = table.Column<string>(type: "text", nullable: false),
                    confidence = table.Column<int>(type: "integer", nullable: true),
                    submitted_at = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_understanding_check_responses", x => x.id);
                    table.ForeignKey(
                        name: "fk_understanding_check_responses_understanding_checks_understa",
                        column: x => x.understanding_check_id,
                        principalSchema: "assessment",
                        principalTable: "understanding_checks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "attempt_answers",
                schema: "assessment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    selected_option_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    is_correct = table.Column<bool>(type: "boolean", nullable: false),
                    points_awarded = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_attempt_answers", x => x.id);
                    table.ForeignKey(
                        name: "fk_attempt_answers_attempts_attempt_id",
                        column: x => x.attempt_id,
                        principalSchema: "assessment",
                        principalTable: "attempts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_attempt_answers_questions_question_id",
                        column: x => x.question_id,
                        principalSchema: "assessment",
                        principalTable: "questions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "question_options",
                schema: "assessment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    is_correct = table.Column<bool>(type: "boolean", nullable: false),
                    order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_question_options", x => x.id);
                    table.ForeignKey(
                        name: "fk_question_options_questions_question_id",
                        column: x => x.question_id,
                        principalSchema: "assessment",
                        principalTable: "questions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_attempt_answers_attempt_id_question_id",
                schema: "assessment",
                table: "attempt_answers",
                columns: new[] { "attempt_id", "question_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_attempt_answers_question_id",
                schema: "assessment",
                table: "attempt_answers",
                column: "question_id");

            migrationBuilder.CreateIndex(
                name: "ix_attempts_evaluation_id_user_id_attempt_number",
                schema: "assessment",
                table: "attempts",
                columns: new[] { "evaluation_id", "user_id", "attempt_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_attempts_user_id_evaluation_id",
                schema: "assessment",
                table: "attempts",
                columns: new[] { "user_id", "evaluation_id" });

            migrationBuilder.CreateIndex(
                name: "ix_challenges_course_id_status",
                schema: "assessment",
                table: "challenges",
                columns: new[] { "course_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_evaluations_course_id_status",
                schema: "assessment",
                table: "evaluations",
                columns: new[] { "course_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_evaluations_lesson_id",
                schema: "assessment",
                table: "evaluations",
                column: "lesson_id");

            migrationBuilder.CreateIndex(
                name: "ix_evaluations_module_id",
                schema: "assessment",
                table: "evaluations",
                column: "module_id");

            migrationBuilder.CreateIndex(
                name: "ix_feedback_entries_attempt_id",
                schema: "assessment",
                table: "feedback_entries",
                column: "attempt_id");

            migrationBuilder.CreateIndex(
                name: "ix_feedback_entries_submission_id",
                schema: "assessment",
                table: "feedback_entries",
                column: "submission_id");

            migrationBuilder.CreateIndex(
                name: "ix_feedback_entries_understanding_check_id",
                schema: "assessment",
                table: "feedback_entries",
                column: "understanding_check_id");

            migrationBuilder.CreateIndex(
                name: "ix_feedback_entries_user_id",
                schema: "assessment",
                table: "feedback_entries",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_lesson_progress_user_id_course_id",
                schema: "assessment",
                table: "lesson_progress",
                columns: new[] { "user_id", "course_id" });

            migrationBuilder.CreateIndex(
                name: "ix_lesson_progress_user_id_lesson_id",
                schema: "assessment",
                table: "lesson_progress",
                columns: new[] { "user_id", "lesson_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_module_completion_rules_course_id",
                schema: "assessment",
                table: "module_completion_rules",
                column: "course_id");

            migrationBuilder.CreateIndex(
                name: "ix_module_completion_rules_module_id",
                schema: "assessment",
                table: "module_completion_rules",
                column: "module_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_module_completions_user_id_module_id",
                schema: "assessment",
                table: "module_completions",
                columns: new[] { "user_id", "module_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_question_options_question_id",
                schema: "assessment",
                table: "question_options",
                column: "question_id");

            migrationBuilder.CreateIndex(
                name: "ix_questions_evaluation_id",
                schema: "assessment",
                table: "questions",
                column: "evaluation_id");

            migrationBuilder.CreateIndex(
                name: "ix_submissions_challenge_id",
                schema: "assessment",
                table: "submissions",
                column: "challenge_id");

            migrationBuilder.CreateIndex(
                name: "ix_submissions_user_id_challenge_id",
                schema: "assessment",
                table: "submissions",
                columns: new[] { "user_id", "challenge_id" });

            migrationBuilder.CreateIndex(
                name: "ix_understanding_check_responses_understanding_check_id",
                schema: "assessment",
                table: "understanding_check_responses",
                column: "understanding_check_id");

            migrationBuilder.CreateIndex(
                name: "ix_understanding_check_responses_user_id_understanding_check_id",
                schema: "assessment",
                table: "understanding_check_responses",
                columns: new[] { "user_id", "understanding_check_id" });

            migrationBuilder.CreateIndex(
                name: "ix_understanding_checks_course_id",
                schema: "assessment",
                table: "understanding_checks",
                column: "course_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "attempt_answers",
                schema: "assessment");

            migrationBuilder.DropTable(
                name: "feedback_entries",
                schema: "assessment");

            migrationBuilder.DropTable(
                name: "lesson_progress",
                schema: "assessment");

            migrationBuilder.DropTable(
                name: "module_completion_rules",
                schema: "assessment");

            migrationBuilder.DropTable(
                name: "module_completions",
                schema: "assessment");

            migrationBuilder.DropTable(
                name: "question_options",
                schema: "assessment");

            migrationBuilder.DropTable(
                name: "submissions",
                schema: "assessment");

            migrationBuilder.DropTable(
                name: "understanding_check_responses",
                schema: "assessment");

            migrationBuilder.DropTable(
                name: "attempts",
                schema: "assessment");

            migrationBuilder.DropTable(
                name: "questions",
                schema: "assessment");

            migrationBuilder.DropTable(
                name: "challenges",
                schema: "assessment");

            migrationBuilder.DropTable(
                name: "understanding_checks",
                schema: "assessment");

            migrationBuilder.DropTable(
                name: "evaluations",
                schema: "assessment");
        }
    }
}
