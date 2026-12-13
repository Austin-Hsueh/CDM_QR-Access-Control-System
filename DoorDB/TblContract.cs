using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace DoorDB
{
    /// <summary>
    /// 補習服務契約（電子簽署）。一份契約對應一位學生與一個繳費期別（附件一當期資料）。
    /// 送出審閱時把契約內容固定成 ReviewHtml；簽署時加上完成紀錄固定成 SignedHtml，兩者皆存雜湊值。
    /// </summary>
    [Table("tblContract")]
    [Index(nameof(UserId))]
    public class TblContract
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        [Comment("學生 UserId")]
        public int UserId { get; set; }
        [ForeignKey("UserId")]
        public virtual TblUser User { get; set; } = null!;

        [Comment("附件一當期資料對應的繳費期別 tblStudentPermissionFee.Id")]
        public int? StudentPermissionFeeId { get; set; }

        [Required]
        [Comment("契約範本版本")]
        public string Version { get; set; } = "";

        [Comment("狀態 1審閱中 2待樂光確認 3已成立 9已作廢")]
        public int Status { get; set; }

        [Required]
        [Comment("送出審閱時固定的契約內容")]
        public string ReviewHtml { get; set; } = "";

        [Required]
        [Comment("ReviewHtml 的 SHA-256")]
        public string ReviewHash { get; set; } = "";

        [Comment("完整文件提供時間（審閱起）")]
        public DateTime ProvidedTime { get; set; }

        [Comment("審閱期滿時間")]
        public DateTime ReviewEndTime { get; set; }

        [Comment("送出審閱的管理者")]
        public string ProvidedBy { get; set; } = "";

        [Comment("是否為未成年（送出審閱時依生日判斷）")]
        public bool IsMinor { get; set; }

        [Comment("學生主動要求提前開始的紀錄（第二條第六款）")]
        public string? EarlyStartNote { get; set; }
        public DateTime? EarlyStartTime { get; set; }
        public string? EarlyStartBy { get; set; }

        [Comment("簽署身分 1成年學生本人 2法定代理人")]
        public int? SignerRole { get; set; }
        public string? SignerName { get; set; }
        [Comment("驗證碼寄送與副本寄送的 Email")]
        public string? SignerEmail { get; set; }
        [Comment("實際送出簽署的登入帳號")]
        public int? SignedByUserId { get; set; }
        public DateTime? SignedTime { get; set; }
        public string? SignedIp { get; set; }
        public string? SignedUserAgent { get; set; }
        [Comment("簽署人勾選的確認項目（逗號分隔）")]
        public string? Checks { get; set; }

        [Comment("簽署完成時固定的契約內容（含完成紀錄）")]
        public string? SignedHtml { get; set; }
        public string? SignedHash { get; set; }

        [Comment("驗證碼 SHA-256（不存明碼）")]
        public string? OtpHash { get; set; }
        public DateTime? OtpSentTime { get; set; }
        public DateTime? OtpExpireTime { get; set; }
        public int OtpAttempts { get; set; }
        [Comment("驗證碼對應的簽署身分")]
        public int? OtpSignerRole { get; set; }

        public DateTime? ConfirmedTime { get; set; }
        public string? ConfirmedBy { get; set; }
        [Comment("成立後副本寄送時間")]
        public DateTime? CopySentTime { get; set; }

        public string? VoidReason { get; set; }

        [Required]
        public DateTime CreatedTime { get; set; }
        [Required]
        public DateTime ModifiedTime { get; set; }
    }
}
