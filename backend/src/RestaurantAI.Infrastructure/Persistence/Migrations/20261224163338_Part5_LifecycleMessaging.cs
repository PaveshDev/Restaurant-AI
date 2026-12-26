using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantAI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Part5_LifecycleMessaging : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_notification_logs_customers_CustomerId",
                table: "notification_logs");

            migrationBuilder.AddColumn<int>(
                name: "MonthlyEmailLimit",
                table: "subscription_plans",
                type: "integer",
                nullable: false,
                defaultValue: 5000);

            migrationBuilder.AddColumn<DateOnly>(
                name: "LastMessagingScan",
                table: "restaurants",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "BirthdayEnabled",
                table: "restaurants",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "BirthdayRewardTitle",
                table: "restaurants",
                type: "text",
                nullable: false,
                defaultValue: "Birthday treat");

            migrationBuilder.AddColumn<int>(
                name: "BirthdayRewardValidDays",
                table: "restaurants",
                type: "integer",
                nullable: false,
                defaultValue: 14);

            migrationBuilder.AddColumn<int>(
                name: "QuietEnd",
                table: "restaurants",
                type: "integer",
                nullable: false,
                defaultValue: 8);

            migrationBuilder.AddColumn<int>(
                name: "QuietStart",
                table: "restaurants",
                type: "integer",
                nullable: false,
                defaultValue: 21);

            migrationBuilder.AddColumn<bool>(
                name: "ReminderEnabled",
                table: "restaurants",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequirePhoneVerification",
                table: "restaurants",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ReviewDelayMinutes",
                table: "restaurants",
                type: "integer",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<bool>(
                name: "ReviewEnabled",
                table: "restaurants",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "SendHour",
                table: "restaurants",
                type: "integer",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddColumn<string>(
                name: "SmsSender",
                table: "restaurants",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TimeZoneId",
                table: "restaurants",
                type: "text",
                nullable: false,
                defaultValue: "UTC");

            migrationBuilder.AddColumn<int>(
                name: "WeeklyCap",
                table: "restaurants",
                type: "integer",
                nullable: false,
                defaultValue: 6);

            migrationBuilder.AddColumn<bool>(
                name: "WelcomeEnabled",
                table: "restaurants",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "CustomerId",
                table: "notification_logs",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "EncodingName",
                table: "notification_logs",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MaskedRecipient",
                table: "notification_logs",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "NotificationId",
                table: "notification_logs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Reason",
                table: "notification_logs",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Segments",
                table: "notification_logs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "SentAtUtc",
                table: "notification_logs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Suppressed",
                table: "notification_logs",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "BirthdayYear",
                table: "customer_rewards",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Notifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReferenceId = table.Column<Guid>(type: "uuid", nullable: true),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Channel = table.Column<int>(type: "integer", nullable: false),
                    ScheduledUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "text", nullable: false),
                    Occurrence = table.Column<string>(type: "text", nullable: false),
                    Finished = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NotificationTemplates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RestaurantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Channel = table.Column<int>(type: "integer", nullable: false),
                    Subject = table.Column<string>(type: "text", nullable: false),
                    Body = table.Column<string>(type: "text", nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationTemplates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PhoneChallenges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TableId = table.Column<Guid>(type: "uuid", nullable: false),
                    PhoneHash = table.Column<string>(type: "text", nullable: false),
                    CodeHash = table.Column<string>(type: "text", nullable: false),
                    ExpiresUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    Consumed = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhoneChallenges", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_notification_logs_NotificationId",
                table: "notification_logs",
                column: "NotificationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notification_logs_ProviderMessageId",
                table: "notification_logs",
                column: "ProviderMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_customer_rewards_TenantId_CustomerId_BirthdayYear",
                table: "customer_rewards",
                columns: new[] { "TenantId", "CustomerId", "BirthdayYear" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_TenantId_Finished_ScheduledUtc",
                table: "Notifications",
                columns: new[] { "TenantId", "Finished", "ScheduledUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_TenantId_IdempotencyKey",
                table: "Notifications",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotificationTemplates_TenantId_RestaurantId_Channel_Kind",
                table: "NotificationTemplates",
                columns: new[] { "TenantId", "RestaurantId", "Channel", "Kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PhoneChallenges_TenantId_PhoneHash_CreatedAtUtc",
                table: "PhoneChallenges",
                columns: new[] { "TenantId", "PhoneHash", "CreatedAtUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_notification_logs_customers_CustomerId",
                table: "notification_logs",
                column: "CustomerId",
                principalTable: "customers",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_notification_logs_customers_CustomerId",
                table: "notification_logs");

            migrationBuilder.DropTable(
                name: "Notifications");

            migrationBuilder.DropTable(
                name: "NotificationTemplates");

            migrationBuilder.DropTable(
                name: "PhoneChallenges");

            migrationBuilder.DropIndex(
                name: "IX_notification_logs_NotificationId",
                table: "notification_logs");

            migrationBuilder.DropIndex(
                name: "IX_notification_logs_ProviderMessageId",
                table: "notification_logs");

            migrationBuilder.DropIndex(
                name: "IX_customer_rewards_TenantId_CustomerId_BirthdayYear",
                table: "customer_rewards");

            migrationBuilder.DropColumn(
                name: "MonthlyEmailLimit",
                table: "subscription_plans");

            migrationBuilder.DropColumn(
                name: "LastMessagingScan",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "BirthdayEnabled",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "BirthdayRewardTitle",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "BirthdayRewardValidDays",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "QuietEnd",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "QuietStart",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "ReminderEnabled",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "RequirePhoneVerification",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "ReviewDelayMinutes",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "ReviewEnabled",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "SendHour",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "SmsSender",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "TimeZoneId",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "WeeklyCap",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "WelcomeEnabled",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "EncodingName",
                table: "notification_logs");

            migrationBuilder.DropColumn(
                name: "MaskedRecipient",
                table: "notification_logs");

            migrationBuilder.DropColumn(
                name: "NotificationId",
                table: "notification_logs");

            migrationBuilder.DropColumn(
                name: "Reason",
                table: "notification_logs");

            migrationBuilder.DropColumn(
                name: "Segments",
                table: "notification_logs");

            migrationBuilder.DropColumn(
                name: "SentAtUtc",
                table: "notification_logs");

            migrationBuilder.DropColumn(
                name: "Suppressed",
                table: "notification_logs");

            migrationBuilder.DropColumn(
                name: "BirthdayYear",
                table: "customer_rewards");

            migrationBuilder.AlterColumn<Guid>(
                name: "CustomerId",
                table: "notification_logs",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_notification_logs_customers_CustomerId",
                table: "notification_logs",
                column: "CustomerId",
                principalTable: "customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
