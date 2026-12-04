# AutoVerify security configuration

## Local development

Email verification and password reset use SMTP. Set secrets with User Secrets (never in `appsettings.json`):

```powershell
dotnet user-secrets init
dotnet user-secrets set "Email:Smtp:Host" "smtp.example.test"
dotnet user-secrets set "Email:Smtp:Port" "587"
dotnet user-secrets set "Email:Smtp:Username" "your-smtp-user"
dotnet user-secrets set "Email:Smtp:Password" "your-smtp-password"
dotnet user-secrets set "Email:Smtp:FromAddress" "no-reply@example.test"
dotnet user-secrets set "Email:Smtp:UseSsl" "true"
```

Development confirmation links use `https://localhost:7057`, the HTTPS URL in `Properties/launchSettings.json`. If you use a different HTTPS port, set `Email:PublicBaseUrl` to that trusted HTTPS origin.

New registrations remain inactive until the email confirmation POST succeeds. If SMTP is not configured or delivery fails, the app reports that failure and provides a resend path; it does not activate the account. Existing accounts created before this change may also need **Resend verification**. Passwords must now be at least 12 characters and contain upper/lowercase letters, a digit and a symbol.

Administrator accounts must enroll an authenticator app at first sign-in before opening Admin pages. Save the one-time recovery codes securely.

## Production / IIS

Configure these values in the IIS environment or a protected secret store; do not commit them:

- `ConnectionStrings__DefaultConnection`: SQL Server connection with a least-privilege application identity; LocalDB is rejected outside Development.
- `AllowedHosts`: explicit host names, such as `autoverify.example.com` (no wildcard).
- `Email__PublicBaseUrl`: the public HTTPS origin, with no path/query.
- `Email__Smtp__Host`, `Email__Smtp__Port`, `Email__Smtp__Username`, `Email__Smtp__Password`, `Email__Smtp__FromAddress`, and `Email__Smtp__UseSsl=true`.
- `BootstrapAdmin__Email` and `BootstrapAdmin__Password` only for initial provisioning. Remove them after the administrator has been created.

The application requires secure SMTP, an HTTPS public origin, explicit allowed hosts, and a non-LocalDB connection string before starting outside Development. Keep ASP.NET Core Data Protection keys in a persistent, access-controlled directory for IIS so cookies and Identity tokens survive app-pool restarts. Grant that directory only to the app-pool identity and deployment operators.

The vehicle photo action accepts up to 45 MB to allow eight 5 MB files plus multipart overhead. Inspection reports accept up to 20 MB. If IIS Request Filtering rejects larger multipart requests first, set `requestFiltering/requestLimits/maxAllowedContentLength` in the deployed `web.config` to at least `47185920` bytes; retain the application-level limits.

After configuring the production connection string and bootstrap administrator, run `dotnet ef database update` using the deployment identity, then start the site over HTTPS. Do not use a developer LocalDB connection for the IIS app pool.
