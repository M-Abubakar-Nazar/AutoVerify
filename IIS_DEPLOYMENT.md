# Local IIS Deployment

These steps publish the `AutoVerifyMVC` ASP.NET Core MVC application to IIS on a Windows development machine.

## Current workstation status

The application has been published locally to `bin\IISPublish`, including its generated `web.config` and `wwwroot` assets. IIS and the ASP.NET Core Module are not installed on this workstation. Enabling IIS Windows features and installing the .NET Hosting Bundle require a Windows administrator. Microsoft's IIS guide confirms that the Hosting Bundle installs the ASP.NET Core Module and must be repaired if it was installed before IIS: [Host ASP.NET Core on Windows with IIS](https://learn.microsoft.com/aspnet/core/host-and-deploy/iis/?view=aspnetcore-10.0).

## 1. Prepare Windows

1. Enable **Internet Information Services** in Windows Features. Include the Web Server role, Static Content, Default Document, Request Filtering, and IIS Management Console.
2. Install the **.NET 10 Hosting Bundle** after IIS is enabled. It installs the ASP.NET Core Module IIS needs to host the app. If IIS is installed after the bundle, run the Hosting Bundle installer again and choose Repair. See Microsoft's [IIS hosting guide](https://learn.microsoft.com/aspnet/core/host-and-deploy/iis/?view=aspnetcore-10.0).

## 2. Configure SQL Server:
   - Create `AutoVerifyDb` on the target SQL Server / SQL Server Express instance.
   - Apply all EF Core migrations **before starting the site**, using a deployment identity (schema owner), not the runtime app pool identity. Startup calls `PaymentVerificationService.SeedPaymentMethodsAsync()`, so the site will fail to start if pending migrations are not yet applied:

   ```powershell
   dotnet ef database update
   ```

   - For an offline/reviewed deployment, generate an idempotent SQL script from the previous baseline instead of running `database update` directly:

   ```powershell
   dotnet ef migrations script <LastAppliedMigration> <TargetMigration> --idempotent -o Apply_PendingMigrations.sql
   ```

   - Grant `IIS APPPOOL\AutoVerifyMVC` read/write (least-privilege DML) access to the application tables (`AspNet*`, `CarListings`, `CarInquiries`, `InspectionReports`, `InspectionReportImages`, `InspectionPayments`, `InspectionRefunds`, `InspectionReschedules`, `ListingPromotions`, `PromotionPayments`, `PaymentMethodConfigurations`, `PaymentVerifications`, `PaymentVerificationDecisions`, `ManagedSaleCases`, `ManagedSaleActivities`, `CarListingImages`, `FavoriteListings`, `VehicleConversations`, `VehicleMessages`, `Notifications`, `SecurityAuditEvents`, and `AccountDeletionRequests`).
   - Store the production connection string outside source control (e.g., environment variable or restricted `appsettings.Production.json`). Do not commit real credentials.

3. Required production environment variables (placeholders only — configure securely in IIS or a protected secret store):
   - `ConnectionStrings__DefaultConnection`: SQL Server connection string without `(localdb)` (LocalDB is rejected outside Development).
   - `AllowedHosts`: explicit host name(s), e.g., `autoverify.example.com` (no `*` wildcard).
   - `Email__PublicBaseUrl`: trusted HTTPS origin only, e.g., `https://autoverify.example.com` (no path, query, or fragment).
   - `Email__Smtp__Host`, `Email__Smtp__Port`, `Email__Smtp__Username`, `Email__Smtp__Password`, `Email__Smtp__FromAddress`, `Email__Smtp__UseSsl=true` (required by startup validation outside Development).
   - `BootstrapAdmin__Email` and `BootstrapAdmin__Password` only for the first startup to provision the initial Administrator, then remove them immediately after verifying login and MFA enrollment.
   - Public signup intentionally offers only Buyer and Seller roles; Inspector accounts are created by an Administrator from the Admin dashboard.

Example for a local SQL Server Express instance using Windows authentication:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.\\SQLEXPRESS;Database=AutoVerifyDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
  }
}
```

Use SQL authentication only when required, and protect the secret with the machine's configuration and filesystem controls.

## 3. Publish the application

Run these commands from `D:\WebProjectFinal\AutoVerifyMVC`:

```powershell
dotnet restore
dotnet publish .\AutoVerifyMVC.csproj -c Release -o D:\Sites\AutoVerifyMVC
```

The publish output contains the generated `web.config` used by the ASP.NET Core Module. Keep that file in the site folder; the .NET SDK creates it during publish. See Microsoft's [IIS publish tutorial](https://learn.microsoft.com/aspnet/core/tutorials/publish-to-iis?view=aspnetcore-10.0).

## 4. Create the IIS site, upload folders, and permissions

1. In IIS Manager, create an application pool named `AutoVerifyMVC`.
2. Set **.NET CLR Version** to **No Managed Code**, **Managed pipeline mode** to **Integrated**, and leave **Enable 32-Bit Applications** disabled on a 64-bit machine.
3. Create a website with physical path `D:\Sites\AutoVerifyMVC`, assign the `AutoVerifyMVC` application pool, and bind it to HTTPS (or a local test port such as `http://localhost:8085` during local setup).
4. Configure filesystem permissions for `IIS APPPOOL\AutoVerifyMVC`:
   - Site root (`D:\Sites\AutoVerifyMVC`): **Read & Execute** only.
   - Upload folders — grant **Modify** only to these three writable application paths (create them during deployment if missing):
     - `D:\Sites\AutoVerifyMVC\App_Data\InspectionReports` — **private** inspection report photos (served exclusively via authenticated/authorized `InspectionReportsController.Image`; never expose as a virtual directory or static path).
     - `D:\Sites\AutoVerifyMVC\App_Data\PaymentReceipts` — **private** manual payment receipts (served exclusively via ownership-checked / Admin MFA `PaymentsController.Receipt`; never expose as a virtual directory or static path).
     - `D:\Sites\AutoVerifyMVC\wwwroot\uploads\listings` — **public** seller-uploaded vehicle listing photos (static files only; disable script/handler execution on this folder in IIS Handler Mappings).
   - Data Protection keys directory (persistent, outside `wwwroot`): grant **Modify** only to `IIS APPPOOL\AutoVerifyMVC` and deployment operators.
5. Configure request-size limits in the deployed `web.config`:
   - Set `system.webServer/security/requestFiltering/requestLimits/@maxAllowedContentLength` to at least `47185920` bytes (45 MB) so up to eight 5 MB vehicle photos plus multipart overhead are accepted (inspection reports allow up to 20 MB; payment receipts allow up to 10 MB). Retain application-level `[RequestSizeLimit]` attributes.
6. Set the app pool's **Load User Profile** setting to `True` so ASP.NET Core Data Protection keys can persist across restarts.
7. Start the site over HTTPS and run the checklist in [MANUAL_QA_CHECKLIST.md](MANUAL_QA_CHECKLIST.md).

## 5. Backups and operational notes

- **Coordinated backups:** Schedule recurring SQL Server backups of `AutoVerifyDb` (full + differential/log as appropriate) alongside filesystem backups of:
  - `App_Data\InspectionReports`
  - `App_Data\PaymentReceipts`
  - `wwwroot\uploads\listings`
  - The persistent ASP.NET Core Data Protection key ring directory
  Back up the database and upload folders together so database references (`InspectionReportImages.Path`, `PaymentVerifications.ReceiptStorageName`, `CarListingImages.Path`) stay consistent during restore.
- **Restore verification:** Periodically test restoring both `AutoVerifyDb` and the three upload folders to a non-production directory and confirm report images, payment receipts, and listing photos still resolve with the expected authorization checks.
- **Manual payment methods:** After first startup, all four seeded payment methods (`JazzCash`, `Easypaisa`, `SadaPay`, `Bank Transfer`) start **disabled**. Enter genuine AutoVerify account details in `/Payments/Methods` before enabling any method for applicants.
- **Seeding and startup:** The app seeds the four Identity roles, optional bootstrap Administrator, demo marketplace listings, and disabled payment methods when it starts.
- **Operational hygiene:** Keep production secrets out of source control, publish only the nested `AutoVerifyMVC` project, do not deploy `App_Data` contents from developer machines, and monitor IIS logs, stdout logs (when temporarily enabled for diagnosis), and Windows Event Viewer if the site fails to start.
- **Pending migration status (pre-deployment reminder):** Ensure `20261207203403_AddAccountDeletionRequests`, `20261219192514_AddManualPaymentVerification`, and `20261219210051_AddPaymentUniqueIndexes` are reviewed and applied to the target database before starting the published application.
