using System.Net;
using System.Net.Mail;
using Jelajah.Domain;
using Jelajah.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Jelajah.Api;

public sealed class Notifications(JelajahDb db, IConfiguration config, TimeProvider clock, IWebHostEnvironment environment)
{
    public void Issued(Booking b) => Enqueue("issued-"+b.Code,b.ContactEmail,"Dokumen Jelajah siap",$"Dokumen untuk pesanan {b.Code} sudah terbit. Buka {PublicUrl()}/booking/{b.Code} untuk melihatnya. Dokumen sandbox tidak berlaku untuk perjalanan.");
    public void Refund(Booking b) => Enqueue("refund-"+b.Code,b.ContactEmail,"Refund Jelajah selesai",$"Refund untuk pesanan {b.Code} selesai pada sandbox. Buka {PublicUrl()}/booking/{b.Code} untuk melihat statusnya.");
    public void Reset(string email, string token) => Enqueue("reset-"+Guid.NewGuid().ToString("N"),email,"Atur ulang kata sandi Jelajah",$"Buka {PublicUrl()}/reset-password?token={Uri.EscapeDataString(token)} dalam 20 menit. Abaikan jika tidak meminta perubahan.");
    public void VerifyEmail(string email,string token) => Enqueue("verify-"+Guid.NewGuid().ToString("N"),email,"Verifikasi email Jelajah",$"Buka {PublicUrl()}/verify-email?token={Uri.EscapeDataString(token)} dalam 20 menit. Abaikan jika tidak membuat akun Jelajah.");
    public bool HasDelivery => !string.IsNullOrWhiteSpace(config["Smtp:Host"]) || environment.IsDevelopment() && config.GetValue<bool>("Demo:Seed");
    string PublicUrl() => (config["Jelajah:PublicUrl"] ?? "http://127.0.0.1:3000").TrimEnd('/');
    void Enqueue(string id,string to,string subject,string body)
    {
        var now=clock.GetUtcNow();
        db.Notifications.Add(new Notification { Id=id,Recipient=to,Subject=subject,Body=body,CreatedAt=now,NextAttemptAt=now });
    }
    public async Task Drain(CancellationToken ct)
    {
        if (!HasDelivery) return;
        var now=clock.GetUtcNow();
        var ids=await db.Notifications.AsNoTracking().Where(n=>n.NextAttemptAt<=now && n.DeliveredAt==null && n.Attempts<6).OrderBy(n=>n.CreatedAt).Select(n=>n.Id).Take(24).ToListAsync(ct);
        foreach(var id in ids)
        {
            var claimed=await db.Notifications.Where(x=>x.Id==id && x.DeliveredAt==null && x.NextAttemptAt<=now).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.NextAttemptAt,now.AddMinutes(2)).SetProperty(x=>x.Attempts,x=>x.Attempts+1),ct);
            if(claimed!=1)continue;
            var n=await db.Notifications.AsNoTracking().SingleAsync(x=>x.Id==id,ct);
            if((n.Id.StartsWith("reset-", StringComparison.Ordinal)||n.Id.StartsWith("verify-", StringComparison.Ordinal)) && n.CreatedAt<=now.AddMinutes(-20))
            {await db.Notifications.Where(x=>x.Id==id).ExecuteDeleteAsync(ct);continue;}
            if(config["Smtp:Host"] is {Length:>0} host)
            {
                using var email=new MailMessage(config["Smtp:From"] ?? "jelajah@example.test",n.Recipient,n.Subject,n.Body);
                var port=config.GetValue("Smtp:Port",587);
                using var smtp=new SmtpClient(host,port){EnableSsl=config.GetValue("Smtp:Tls",true)};
                if(config["Smtp:Username"] is {Length:>0} user)smtp.Credentials=new NetworkCredential(user,config["Smtp:Password"]);
                await smtp.SendMailAsync(email,ct);
            }
            else
            {
                var dir=config["Demo:Mailbox"] ?? Path.Combine(environment.ContentRootPath,".mail");
                if(OperatingSystem.IsWindows())Directory.CreateDirectory(dir);
                else Directory.CreateDirectory(dir,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
                var path=Path.Combine(dir,n.Id+".txt");
                await File.WriteAllTextAsync(path,$"Untuk: {n.Recipient}\nSubjek: {n.Subject}\n\n{n.Body}\n",ct);
            }
            await db.Notifications.Where(x=>x.Id==id).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.DeliveredAt,now).SetProperty(x=>x.Body,""),ct);
        }
    }
}
