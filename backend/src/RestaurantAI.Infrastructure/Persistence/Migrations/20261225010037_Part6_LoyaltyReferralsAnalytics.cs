using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantAI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Part6_LoyaltyReferralsAnalytics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AiQuota",
                table: "restaurants",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AttributionDays",
                table: "restaurants",
                type: "integer",
                nullable: false,
                defaultValue: 7);

            migrationBuilder.AddColumn<int>(
                name: "EmailQuota",
                table: "restaurants",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FriendOffer",
                table: "restaurants",
                type: "text",
                nullable: false,
                defaultValue: "10% off your first visit");

            migrationBuilder.AddColumn<string>(
                name: "HostOffer",
                table: "restaurants",
                type: "text",
                nullable: false,
                defaultValue: "10% off your next visit");

            migrationBuilder.AddColumn<decimal>(
                name: "PointsRate",
                table: "restaurants",
                type: "numeric",
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<int>(
                name: "RedemptionBonus",
                table: "restaurants",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ReferralDays",
                table: "restaurants",
                type: "integer",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<int>(
                name: "ReferralLimit",
                table: "restaurants",
                type: "integer",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddColumn<int>(
                name: "SmsQuota",
                table: "restaurants",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PaidUtc",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Anonymised",
                table: "customers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "AccessLink",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Digest = table.Column<string>(type: "text", nullable: false),
                    ExpiresUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Invitation = table.Column<bool>(type: "boolean", nullable: false),
                    Used = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccessLink", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AdminAction",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Actor = table.Column<Guid>(type: "uuid", nullable: false),
                    Target = table.Column<Guid>(type: "uuid", nullable: false),
                    Details = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminAction", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LoyaltyAccount",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Balance = table.Column<int>(type: "integer", nullable: false),
                    Wallet = table.Column<string>(type: "text", nullable: true),
                    ReferralToken = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoyaltyAccount", x => x.Id);
                    table.CheckConstraint("NonNegativeBalance", "\"Balance\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "LoyaltyReward",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Cost = table.Column<int>(type: "integer", nullable: false),
                    Days = table.Column<int>(type: "integer", nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoyaltyReward", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LoyaltyTransaction",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Delta = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    Reference = table.Column<Guid>(type: "uuid", nullable: false),
                    Actor = table.Column<Guid>(type: "uuid", nullable: false),
                    Reason = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoyaltyTransaction", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Referral",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReferrerId = table.Column<Guid>(type: "uuid", nullable: false),
                    FriendId = table.Column<Guid>(type: "uuid", nullable: false),
                    QualifiedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Referral", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReferralReward",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReferralId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    RewardId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReferralReward", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RewardRedemption",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    RewardId = table.Column<Guid>(type: "uuid", nullable: false),
                    Actor = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsVoid = table.Column<bool>(type: "boolean", nullable: false),
                    Reason = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RewardRedemption", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TenantId_PaidUtc",
                table: "Orders",
                columns: new[] { "TenantId", "PaidUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_customers_TenantId_FirstSeenAtUtc",
                table: "customers",
                columns: new[] { "TenantId", "FirstSeenAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_customer_rewards_TenantId_IssuedAtUtc",
                table: "customer_rewards",
                columns: new[] { "TenantId", "IssuedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AccessLink_Digest",
                table: "AccessLink",
                column: "Digest",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyAccount_ReferralToken",
                table: "LoyaltyAccount",
                column: "ReferralToken",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyAccount_TenantId_CustomerId",
                table: "LoyaltyAccount",
                columns: new[] { "TenantId", "CustomerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyAccount_Wallet",
                table: "LoyaltyAccount",
                column: "Wallet",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyReward_TenantId",
                table: "LoyaltyReward",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyTransaction_TenantId_CreatedAtUtc",
                table: "LoyaltyTransaction",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyTransaction_TenantId_Kind_Reference",
                table: "LoyaltyTransaction",
                columns: new[] { "TenantId", "Kind", "Reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Referral_TenantId_FriendId",
                table: "Referral",
                columns: new[] { "TenantId", "FriendId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Referral_TenantId_ReferrerId_CreatedAtUtc",
                table: "Referral",
                columns: new[] { "TenantId", "ReferrerId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReferralReward_ReferralId_CustomerId",
                table: "ReferralReward",
                columns: new[] { "ReferralId", "CustomerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RewardRedemption_TenantId_CreatedAtUtc",
                table: "RewardRedemption",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_RewardRedemption_TenantId_RewardId_IsVoid",
                table: "RewardRedemption",
                columns: new[] { "TenantId", "RewardId", "IsVoid" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccessLink");

            migrationBuilder.DropTable(
                name: "AdminAction");

            migrationBuilder.DropTable(
                name: "LoyaltyAccount");

            migrationBuilder.DropTable(
                name: "LoyaltyReward");

            migrationBuilder.DropTable(
                name: "LoyaltyTransaction");

            migrationBuilder.DropTable(
                name: "Referral");

            migrationBuilder.DropTable(
                name: "ReferralReward");

            migrationBuilder.DropTable(
                name: "RewardRedemption");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TenantId_PaidUtc",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_customers_TenantId_FirstSeenAtUtc",
                table: "customers");

            migrationBuilder.DropIndex(
                name: "IX_customer_rewards_TenantId_IssuedAtUtc",
                table: "customer_rewards");

            migrationBuilder.DropColumn(
                name: "AiQuota",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "AttributionDays",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "EmailQuota",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "FriendOffer",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "HostOffer",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "PointsRate",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "RedemptionBonus",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "ReferralDays",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "ReferralLimit",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "SmsQuota",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "PaidUtc",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "Anonymised",
                table: "customers");
        }
    }
}
