using System.Globalization;
using System.Net;

namespace Cibn.Api.Infrastructure.Mail;

public static class EmailTemplates
{
    /// <summary>The "new encryption keys" email. Same markup and wording as the original template.</summary>
    public static string GenerateKeyEmail(string recipientName, string iv, string secret, DateTime? now = null)
    {
        var timestamp = now ?? DateTime.Now;
        var date = timestamp.ToString("d", CultureInfo.InvariantCulture); // e.g. 12/13/2026, like Node's en-US default
        var name = WebUtility.HtmlEncode(string.IsNullOrEmpty(recipientName) ? "there" : recipientName);

        return $$"""

  <!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="UTF-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>Encryption Keys</title>
  <style>
    body {
      font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif;
      background-color: #f9f9f9;
      margin: 0;
      padding: 0;
    }
    .container {
      max-width: 600px;
      margin: 30px auto;
      background: #ffffff;
      border-radius: 12px;
      box-shadow: 0 2px 10px rgba(0,0,0,0.08);
      overflow: hidden;
    }
    .header {
      text-align: center;
      padding: 20px;
      font-weight: bold;
      font-size: 20px;
      color: #333;
    }
    .content {
      padding: 25px;
      line-height: 1.6;
      color: #333;
    }
    .key-box {
      background-color: #f1f5f9;
      padding: 12px 15px;
      border-radius: 8px;
      font-family: 'Courier New', monospace;
      font-size: 14px;
      word-wrap: break-word;
      margin: 10px 0;
      font-weight: bold;
    }
    .footer {
      text-align: center;
      padding: 15px;
      font-size: 12px;
      color: #777;
      border-top: 1px solid #eee;
    }
  </style>
</head>
<body>
  <div class="container">
    <div class="header">
      Encryption Keys
    </div>
    <div class="content">
      <p>Hi {{name}},</p>
      <p>Here are your new encryption parameters generated on <strong>{{date}}</strong>:</p>

      <p><strong>Initialization Vector (IV):</strong></p>
      <div class="key-box"><strong>{{WebUtility.HtmlEncode(iv)}}</strong></div>

      <p><strong>Secret Key:</strong></p>
      <div class="key-box"><strong>{{WebUtility.HtmlEncode(secret)}}</strong></div>

      <p><strong>Note:</strong> Keep these values private and secure. Do not share them publicly or over unsecured channels.</p>
    </div>
    <div class="footer">
      © {{timestamp.Year}} SecureKey System. All rights reserved.
    </div>
  </div>
</body>
</html>

""";
    }
}
