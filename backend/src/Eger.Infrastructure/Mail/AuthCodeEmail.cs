using System.Net;

namespace Eger.Infrastructure.Mail;

// Один шаблон листа з кодом для SMTP і для Brevo.
// JavaScript у листах поштовики вирізають, тому кнопки «Скопіювати» тут бути не може:
// код стоїть окремо великим шрифтом (його легко виділити), а ще він є в темі листа,
// звідки його видно прямо в сповіщенні. Gmail на телефоні сам пропонує «Копіювати код».
internal static class AuthCodeEmail
{
    public const int LifetimeMinutes = 5;

    public static string Subject(string code) => $"{code} — код входу в EGER";

    public static string Text(string code) =>
        $"Код входу в EGER: {code}\n\n" +
        $"Код дійсний {LifetimeMinutes} хвилин і спрацює лише один раз.\n" +
        "Якщо ви не входили в EGER, просто проігноруйте цей лист.";

    public static string Html(string code)
    {
        var safe = WebUtility.HtmlEncode(code);
        return $$"""
<!DOCTYPE html>
<html lang="uk">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Код входу в EGER</title>
</head>
<body style="margin:0;padding:0;background:#0b1712;">
<div style="display:none;max-height:0;overflow:hidden;opacity:0;">Ваш код: {{safe}}. Дійсний {{LifetimeMinutes}} хвилин.</div>
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#0b1712;padding:32px 12px;">
  <tr>
    <td align="center">
      <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:480px;background:#10241b;border:1px solid #234536;border-radius:16px;font-family:Segoe UI,Roboto,Helvetica,Arial,sans-serif;color:#e7e5e4;">
        <tr>
          <td style="padding:28px 32px 8px;">
            <span style="display:inline-block;padding:6px 12px;border-radius:10px;background:#16392a;color:#e3b15a;font-weight:700;font-size:18px;letter-spacing:1px;">EGER</span>
          </td>
        </tr>
        <tr>
          <td style="padding:12px 32px 0;">
            <h1 style="margin:0 0 8px;font-size:22px;color:#f5f5f4;">Підтвердження входу</h1>
            <p style="margin:0;font-size:15px;line-height:1.5;color:#c7c2bd;">Введіть цей код у вікні входу, щоб завершити авторизацію.</p>
          </td>
        </tr>
        <tr>
          <td align="center" style="padding:24px 32px;">
            <div style="display:inline-block;padding:18px 28px;border-radius:12px;background:#0b1712;border:1px dashed #e3b15a;font-family:Consolas,Menlo,monospace;font-size:34px;font-weight:700;letter-spacing:10px;color:#e3b15a;user-select:all;-webkit-user-select:all;">{{safe}}</div>
            <p style="margin:10px 0 0;font-size:12px;color:#8f8a85;">Натисніть на код двічі, щоб виділити, і скопіюйте.</p>
          </td>
        </tr>
        <tr>
          <td style="padding:0 32px 28px;">
            <p style="margin:0 0 6px;font-size:14px;color:#c7c2bd;">Код дійсний <b style="color:#f5f5f4;">{{LifetimeMinutes}} хвилин</b> і спрацює лише один раз.</p>
            <p style="margin:0;font-size:13px;color:#8f8a85;">Якщо ви не входили в EGER, просто проігноруйте цей лист — без коду ніхто не увійде.</p>
          </td>
        </tr>
      </table>
      <p style="margin:16px 0 0;font-family:Segoe UI,Roboto,Helvetica,Arial,sans-serif;font-size:12px;color:#5f6b65;">EGER · навчальна система оцінювання та звітності</p>
    </td>
  </tr>
</table>
</body>
</html>
""";
    }
}
