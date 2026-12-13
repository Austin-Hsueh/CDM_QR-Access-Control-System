using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DoorWebDB.Migrations
{
    public partial class AddContractSigning : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Birthday",
                table: "tblUser",
                type: "longtext",
                nullable: true,
                comment: "出生年月日 yyyy-MM-dd")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Gender",
                table: "tblUser",
                type: "longtext",
                nullable: false,
                comment: "性別(選填)")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "GuardianAddress",
                table: "tblUser",
                type: "longtext",
                nullable: false,
                comment: "法定代理人地址")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "GuardianEmail",
                table: "tblUser",
                type: "longtext",
                nullable: false,
                comment: "法定代理人Email")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "GuardianName",
                table: "tblUser",
                type: "longtext",
                nullable: false,
                comment: "法定代理人姓名")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "GuardianPhone",
                table: "tblUser",
                type: "longtext",
                nullable: false,
                comment: "法定代理人電話")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "GuardianRelationship",
                table: "tblUser",
                type: "longtext",
                nullable: false,
                comment: "法定代理人與學生關係")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "MaxStudents",
                table: "tblCourseFee",
                type: "int",
                nullable: true,
                comment: "人數上限");

            migrationBuilder.AddColumn<int>(
                name: "MinutesPerLesson",
                table: "tblCourseFee",
                type: "int",
                nullable: true,
                comment: "每堂分鐘數");

            migrationBuilder.AddColumn<int>(
                name: "PlanType",
                table: "tblCourseFee",
                type: "int",
                nullable: false,
                defaultValue: 0,
                comment: "契約方案類型 0未設定 1五週次四堂 2六十天四堂 3單堂");

            migrationBuilder.AddColumn<int>(
                name: "SingleLessonPrice",
                table: "tblCourseFee",
                type: "int",
                nullable: true,
                comment: "單堂價(退費計算用)");

            migrationBuilder.CreateTable(
                name: "tblContract",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    UserId = table.Column<int>(type: "int", nullable: false, comment: "學生 UserId"),
                    StudentPermissionFeeId = table.Column<int>(type: "int", nullable: true, comment: "附件一當期資料對應的繳費期別 tblStudentPermissionFee.Id"),
                    Version = table.Column<string>(type: "longtext", nullable: false, comment: "契約範本版本")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<int>(type: "int", nullable: false, comment: "狀態 1審閱中 2待樂光確認 3已成立 9已作廢"),
                    ReviewHtml = table.Column<string>(type: "longtext", nullable: false, comment: "送出審閱時固定的契約內容")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReviewHash = table.Column<string>(type: "longtext", nullable: false, comment: "ReviewHtml 的 SHA-256")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ProvidedTime = table.Column<DateTime>(type: "datetime(6)", nullable: false, comment: "完整文件提供時間（審閱起）"),
                    ReviewEndTime = table.Column<DateTime>(type: "datetime(6)", nullable: false, comment: "審閱期滿時間"),
                    ProvidedBy = table.Column<string>(type: "longtext", nullable: false, comment: "送出審閱的管理者")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IsMinor = table.Column<bool>(type: "tinyint(1)", nullable: false, comment: "是否為未成年（送出審閱時依生日判斷）"),
                    EarlyStartNote = table.Column<string>(type: "longtext", nullable: true, comment: "學生主動要求提前開始的紀錄（第二條第六款）")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EarlyStartTime = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    EarlyStartBy = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SignerRole = table.Column<int>(type: "int", nullable: true, comment: "簽署身分 1成年學生本人 2法定代理人"),
                    SignerName = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SignerEmail = table.Column<string>(type: "longtext", nullable: true, comment: "驗證碼寄送與副本寄送的 Email")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SignedByUserId = table.Column<int>(type: "int", nullable: true, comment: "實際送出簽署的登入帳號"),
                    SignedTime = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    SignedIp = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SignedUserAgent = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Checks = table.Column<string>(type: "longtext", nullable: true, comment: "簽署人勾選的確認項目（逗號分隔）")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SignedHtml = table.Column<string>(type: "longtext", nullable: true, comment: "簽署完成時固定的契約內容（含完成紀錄）")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SignedHash = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OtpHash = table.Column<string>(type: "longtext", nullable: true, comment: "驗證碼 SHA-256（不存明碼）")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OtpSentTime = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    OtpExpireTime = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    OtpAttempts = table.Column<int>(type: "int", nullable: false),
                    OtpSignerRole = table.Column<int>(type: "int", nullable: true, comment: "驗證碼對應的簽署身分"),
                    ConfirmedTime = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ConfirmedBy = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CopySentTime = table.Column<DateTime>(type: "datetime(6)", nullable: true, comment: "成立後副本寄送時間"),
                    VoidReason = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedTime = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ModifiedTime = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tblContract", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tblContract_tblUser_UserId",
                        column: x => x.UserId,
                        principalTable: "tblUser",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_tblContract_UserId",
                table: "tblContract",
                column: "UserId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tblContract");

            migrationBuilder.DropColumn(
                name: "Birthday",
                table: "tblUser");

            migrationBuilder.DropColumn(
                name: "Gender",
                table: "tblUser");

            migrationBuilder.DropColumn(
                name: "GuardianAddress",
                table: "tblUser");

            migrationBuilder.DropColumn(
                name: "GuardianEmail",
                table: "tblUser");

            migrationBuilder.DropColumn(
                name: "GuardianName",
                table: "tblUser");

            migrationBuilder.DropColumn(
                name: "GuardianPhone",
                table: "tblUser");

            migrationBuilder.DropColumn(
                name: "GuardianRelationship",
                table: "tblUser");

            migrationBuilder.DropColumn(
                name: "MaxStudents",
                table: "tblCourseFee");

            migrationBuilder.DropColumn(
                name: "MinutesPerLesson",
                table: "tblCourseFee");

            migrationBuilder.DropColumn(
                name: "PlanType",
                table: "tblCourseFee");

            migrationBuilder.DropColumn(
                name: "SingleLessonPrice",
                table: "tblCourseFee");
        }
    }
}
