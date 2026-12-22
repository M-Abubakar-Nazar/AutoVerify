# AutoVerify — Manual Browser QA Checklist

Use this checklist **after** the pending EF Core migrations have been reviewed and approved/applied to `AutoVerifyDb` (or a staging SQL Server database).

## 0. Pre-flight Checks
- [ ] All pending migrations applied (`20261207203403_AddAccountDeletionRequests`, `20261219192514_AddManualPaymentVerification`, `20261219210051_AddPaymentUniqueIndexes`).
- [ ] App starts cleanly with no exceptions; four default payment methods are seeded **disabled** and hidden from applicants.
- [ ] `dotnet ef migrations has-pending-model-changes` reports no pending model changes.
- [ ] Browser DevTools Console shows **no CSP violations** or JavaScript errors on Home, Dashboards, Vehicle Details, and Payments pages.

## 1. Public / Guest Flows
- [ ] Home page loads featured cars, hero search, and footer cleanly on desktop and mobile widths.
- [ ] Search filters work individually and combined: Make/Model, Price Range, Year From/To, Location, Powertrain (`EV`, `Hybrid`, `Petrol`, `Diesel`), Transmission (`Automatic`, `Manual`), Assembly (`Local`/`Imported`), Engine CC From/To, **Body Type**, and **4x4 / AWD**.
- [ ] Sorting (`newest`, `price-asc`, `price-desc`, `year-desc`, `mileage-asc`) reorders within each tier while keeping **Sell It For Me > Active Paid Promotion > Ordinary** priority intact.
- [ ] "Show more cars" pagination loads the next page without duplicates or losing active filters.
- [ ] Opening `/Home/VehicleDetails/{id}` for a `Sold`, `Reserved`, or `Unavailable` vehicle displays the read-only historical banner, hides inspection request and messaging forms, and **does not** show inspection reports while logged out.
- [ ] Opening `/Home/VehicleDetails/{id}` for a `Removed` vehicle returns `404`.
- [ ] Direct navigation to `/Dashboard/Buyer`, `/Dashboard/Seller`, `/Dashboard/Inspector`, `/Dashboard/Admin`, `/Payments/History`, `/Payments/Review`, `/Payments/Methods` redirects guests to Login.

## 2. Authentication & Dual Buyer/Seller Account
- [ ] Public signup allows **only** `Buyer` or `Seller` (never `Inspector` or `Administrator`).
- [ ] Buyer signup activates immediately (`EmailConfirmed = true`) and signs in straight to Buyer dashboard.
- [ ] Buyer activates Seller capability via `/Account/ActivateSeller` using the same account; header shows working **Buyer view** / **Seller view** workspace switcher inside a valid `<li>` nav item.
- [ ] Password policy enforces 12+ characters with uppercase, lowercase, digit, symbol, and rejects common passwords.
- [ ] Lockout triggers after 5 failed login attempts (15-minute window).
- [ ] Logout uses POST with anti-forgery token and ends the session.

## 3. Buyer Workflows
- [ ] Favorites toggle saves/removes available listings and persists across reloads.
- [ ] `VehicleDetails` for another seller's `Available` listing shows the **inline inspection request form** with the server-calculated fee (5,000 / 6,000 / 7,000 special cap once) and submits via AJAX with inline feedback; clicking **Request inspection** on Home while signed in as a Buyer jumps directly to `#inline-inspection-request`.
- [ ] Navbar **Notifications → View all** opens `/Notifications` showing only the current user's notification history in Pakistan time with unread/read badges and Mark all as read.
- [ ] Duplicate active inspection request for the same vehicle is blocked.
- [ ] Buyer cannot view appointment time or private inspector details before payment approval (`PaidAtUtc == null`).
- [ ] After Seller approves and Admin assigns an inspector (`AwaitingPayment`), clicking **Payment Details** opens `/Payments/SubmitInspection` with exact 100% payable amount.
- [ ] Uploading a disallowed file (e.g., `.exe` renamed to `.png`) or >10 MB file fails validation; uploading a valid JPG/PNG/PDF creates an `AwaitingVerification` submission.
- [ ] Submitting a second receipt while one is `AwaitingVerification` is blocked.
- [ ] From `/Payments/History`, Buyer can **download their own receipt**; attempting to access another user's `/Payments/Receipt/{id}` returns `404`.
- [ ] After Admin approves payment, status becomes `Scheduled` and appointment/inspector details unlock.
- [ ] Buyer can propose a reschedule after payment & scheduling; appointment pauses until Seller and Admin both confirm.
- [ ] Buyer can cancel before `In Progress`: open `AwaitingVerification` payment verification is marked `Cancelled`; if already paid, a `RefundPending` record appears in Admin's refund queue.
- [ ] Buyer can message a seller privately from `VehicleDetails` and reply from `/Dashboard/Messages`.
- [ ] Authenticated Buyer can view published inspection reports on `Sold`, `Reserved`, and `Unavailable` vehicles (with observed-condition disclaimer and inspection date), but **cannot** see `Restricted` reports or their images (`403`).
- [ ] Buyer can submit an Account Deletion Request (min 10 chars) and see pending status.

## 4. Seller Workflows
- [ ] Free ordinary listing creation works without any listing fee; validates engine CC, location, body type, 4x4, EV, import declaration, and up to 8 images (≤5 MB each, JPEG/PNG/WebP).
- [ ] Editing listing details (`BodyType` dropdown matching search filters) and deleting gallery images updates the listing and invalidates public cache.
- [ ] Seller inspection request is available **only** on `Available` owned listings; fee reflects **85% seller / 15% company concession** (`AwaitingSellerPayment`).
- [ ] Seller approves/rejects a Buyer inspection request (3-day deadline); unapproved requests expire automatically after 3 days.
- [ ] Paid promotion purchase creates `PendingPayment` order with exact CC band fee (`≤800 CC: 500`, `≤2,000 CC: 1,000`, `>2,000 CC: 1,500`). Listing does **not** show as promoted until Admin approves the manual payment receipt.
- [ ] Sell It For Me requires reading & checking the bilingual Urdu/English agreement (`draft-en-ur-v1`), records acceptance timestamp, shows the 4–5% asking-price guide once Admin evaluates, enforces asking price within range, supports cancellation request and independent-sale reporting.
- [ ] Seller cannot mark a listing `Sold` while an active managed-sale case exists (`ActiveMarketing` / `ExtendedFreePeriod`).
- [ ] Seller can submit an Account Deletion Request.

## 5. Inspector Workflows
- [ ] Inspector account can only be created by Admin; cannot self-register.
- [ ] Inspector sees only assigned jobs (cannot start/submit another inspector's job).
- [ ] Paid `Scheduled` job can be started (`In Progress`).
- [ ] Submitting inspection report requires all 10 checklist items (`Excellent`/`Good`/`Poor`), **3 extra EV checks for EV vehicles**, and 3 fresh photos (`Engine`, `Interior`, `Body`, ≤5 MB JPEG/PNG/WebP).
- [ ] Submitted report enters `ReportSubmitted` for Admin review; Inspector cannot publish or alter published reports directly.
- [ ] When Admin requests revision, the prior report version remains preserved and resubmission creates `Version + 1`.

## 6. Administrator Workflows (MFA Required)
- [ ] First sign-in enforces TOTP authenticator enrollment and generates recovery codes.
- [ ] Admin without MFA is denied (`403`) on `/Payments/Receipt/{id}` and all `AdminMfa`-protected routes.
- [ ] `/Payments/Methods`: save a **disabled** method with blank fields (must succeed); attempt to **enable** with blank fields (must fail); add a custom method with spaces (e.g., `"Demo Bank"`), verify `<label for>` works cleanly and no duplicate HTML IDs exist.
- [ ] `/Payments/Review`: approve Buyer (100%), Seller (85% → `AwaitingInspectorAssignment`), and Promotion (45-day `Active` + `PromotionPayment`) receipts; reject with mandatory reason and confirm applicant can resubmit.
- [ ] Assign approved inspector and future appointment time to an eligible inquiry.
- [ ] **Restrict a published report** with mandatory reason: blank reason fails; valid reason sets status to `Restricted`, hides report from `VehicleDetails`, returns `403` on report image URL for non-Admins, audits `InspectionReportRestricted`, and notifies parties.
- [ ] **Manual promotion expiry reminder**: button appears only when `Active`, ≤2 days left, and not yet sent; clicking once sends 1 notification and replaces button with `Sent <time>`; duplicate trigger fails safely.
- [ ] Approve pending inspection refund (`RefundPending` → `Refunded`).
- [ ] Cancel an unpaid inquiry (closes any open `AwaitingVerification` payment verification with Admin `Cancelled` decision) and reopen it — confirm it **never** jumps to legacy `"Pending"` claim queue.
- [ ] Sell It For Me: evaluate market value, record physical inspection & start 30+15-day mandate, test single-outcome closure (`IndependentSale` = fee + 30,000; `VoluntaryCancellation` = fee + 10,000; never stacked), record cleared sale (verify 3M/8M whole-price commission & 15k net floor), and record payout.
- [ ] Account deletion requests: verify `data-confirm` prompt appears on **Approve** (no CSP violation), approving disables sign-in & anonymizes PII while retaining transaction/audit history.
- [ ] Suspend/restore user accounts (cannot suspend self or last active Admin).
- [ ] **Security audit log** (`/Dashboard/AuditLog`, linked from Admin header) loads latest 200 events in Pakistan time and filters by event type and outcome; non-Admins and Admins without MFA are denied.

## 7. Accessibility, Security & Responsive Spot Checks
- [ ] Verify navbar `Messages` link sits cleanly inside an `<li class="nav-item">` with no visual overlap at mobile/tablet/desktop breakpoints.
- [ ] Keyboard-tab through Home search, Buyer search (incl. `Year from`/`to`, `Engine CC from`/`to`), Seller managed-sale controls, Admin tables, and Payment Methods forms; confirm every control has a visible or `aria-label` accessible name.
- [ ] Confirm all `TempData` status/error banners announce properly (`role="status"` / `role="alert"`).
- [ ] Confirm anti-forgery rejection (400) if a POST form is submitted without `__RequestVerificationToken`.

## 8. Day 28 Managed Sale Reminder & Inspection Payment UI
- [ ] On Day 28 of an active `ActiveMarketing` Sell It For Me case (unsold), Seller receives a single `ManagedSaleDay28Reminder` notification with the 30-day end time in Pakistan time (PKT).
- [ ] Seller Dashboard shows the Day 28 reminder banner with **Accept Additional 15 Days** and **Decline Additional 15 Days** buttons.
- [ ] Accepting before Day 30 records `ExtensionAccepted` with PKT timestamp; after Day 30 elapses unsold, status transitions to `ExtendedFreePeriod` for 15 days (total 45 days) with no further extension.
- [ ] Declining before Day 30 records `ExtensionDeclined` with PKT timestamp; at Day 30, mandate ends as `Unsold` (`CompanyBearsInspectionExpense`) without entering `ExtendedFreePeriod`.
- [ ] Duplicate reminders, duplicate accept/decline submissions, responses after Day 30, and extensions on `Sold` vehicles are all blocked.
- [ ] Buyer inspection payment button (**Payment Details**) appears in `/Dashboard/Buyer` once status is `AwaitingPayment` (after Seller approval and Admin inspector assignment) and opens `/Payments/SubmitInspection?inquiryId={id}` with 100% fee.
- [ ] Seller inspection button on an `Available` owned listing submits to `/Dashboard/RequestSellerInspection`, redirects to `/Payments/SubmitInspection?inquiryId={id}` with 85% payable (15% company concession), and also shows **Payment Details** in `/Dashboard/Seller` while `AwaitingSellerPayment`.
- [ ] On `/Payments/SubmitInspection`, configured & enabled payment methods appear in the dropdown; if none are enabled in `/Payments/Methods`, the info notice appears instead of the transfer form.

## 9. Footer Contrast, Back Navigation & Admin Queues
- [ ] Footer `Privacy Policy` and `Terms & Conditions` links are clearly visible in normal, hover, visited, and keyboard-focus states against the white footer background.
- [ ] Inner pages (`/Home/Privacy`, `/Home/Terms`, `/Dashboard/*`, `/Payments/*`, `/Account/*`) display `← Back` at top-left and navigate safely to same-site history or role dashboard fallback; Homepage and VehicleDetails omit duplicate Back buttons.
- [ ] Expired Buyer requests in `/Dashboard/Buyer` display the 3-day expiry message and **Request Inspection Again** link.
- [ ] Rejected payment receipts on Buyer and Seller dashboards display the rejection reason and **Resubmit Payment Receipt** button; `AwaitingVerification` receipts show **Awaiting Verification** instead of duplicate payment buttons.
- [ ] `/Dashboard/Admin` displays **Pending Seller Inspection Requests** and queue counts for all Buyer/Seller/Payment states; `/Payments/Review` shows both pending receipts and **Recent Approved & Rejected Payments**.
