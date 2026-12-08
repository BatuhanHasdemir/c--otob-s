# Graph Report - BusTicket  (2026-12-08)

## Corpus Check
- 365 files · ~186,466 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 5 file(s) not represented in the graph (top: (none) 2, .props 2, .css 1)

## Summary
- 4222 nodes · 12687 edges · 196 communities (166 shown, 30 thin omitted)
- Extraction: 86% EXTRACTED · 14% INFERRED · 0% AMBIGUOUS · INFERRED: 1763 edges (avg confidence: 0.85)
- Token cost: 969,755 input · 0 output

## Community Hubs (Navigation)
- Auth and Company Test Helpers
- Trip Integration Tests
- Shared Contract Namespaces
- Booking Integration Tests
- Web Client Test Doubles
- Domain and Infrastructure Imports
- Text Formatting Unit Tests
- Integration Test Infrastructure
- Audit Draft Collection
- Web BusTicketApi Client
- Audit Viewer and Text
- Ticket DTO Mapping
- Seat Selection and Passengers
- Controller HTTP Attributes
- Persistence Convention Tests
- Company Management Service
- Core Entity Configurations
- Ticket Cancellation Service
- Seat Layout Editor
- Company Trip Service
- EF Core Migrations
- Solution Projects
- Identity and Auth Service
- EF Core Namespace Imports
- Fleet and PDF Domain Files
- Identity Seeding and DbContext
- API Controller Imports
- Refresh Token Rotation
- Purchase Flow Concepts
- API Factory and Error Tests
- Bus Service
- Audit Log Service
- Booking Service Purchase
- Bus Type Edit Page
- Company Buses Page
- Bus Type Service
- Route Explorer Component
- Payment Entity
- City and Connection Queries
- Company Detail Page
- Seat Claim Domain Rules
- Auth and Audit Namespaces
- Turkey Time Display
- Infrastructure DI Setup
- Trip Booking Page
- Web Auth API
- Booking Aggregate
- DbContext Abstraction and Cities
- Bulk Trips Page
- Register Page and AuthLayout
- Fleet API Tests
- Map Scene Geometry
- Password Change Components
- Themes and Hero Video
- Main Layout and App Bar
- Enums and Value Converters
- Demo Catalog Seed
- Theme Preference Store
- Seat Layout Validation
- Recurring Trip Schedule
- Search Form and Cities
- Company Trips Page
- Trip Status Rows
- Adjacent-Seat Gender Policy
- Audit Log List
- Trip Forms
- Route Map View
- Trip Entity Tests
- Refund Policy Tiers
- JWT and Refresh Sessions
- Trip Search Service
- Payment Gateway
- Demo Data Seeder
- Map Pin Layout
- Domain Entities Overview
- Trip Edit Page
- Platform Companies Page
- Browser Session Storage
- Trip Date Features
- JWT Options and Issuer
- Session Manager Tests
- Ticket Entity
- Bus Type Entity
- Trip Seat Inventory
- Map and Search Concepts
- Phase 4 Purchase Concepts
- Phase 13 Motion Concepts
- Booking Detail and Downloads
- Audit Log Integration Tests
- PDF Ticket Generation
- Weekly Routes and Offers
- Refund Entity
- Concurrency Tests
- Phase 8 Startup Concepts
- API Launch Settings
- Web Launch Settings
- Trip Date Window
- JWT Auth State Provider
- Audit Log Pages
- Plan Decisions and Demo
- Public Trip Endpoints
- Login Page
- Company Trip Rules
- Booking Sweeper
- Form Validation Contracts
- Project Layers
- API CORS and Rate Limits
- Phase 1 Identity Concepts
- Phase 7 Admin Concepts
- Bus Types Page
- Search Results Page
- Refund Policy Options
- Turkey Map Data
- Global Exception Handler
- Purchase Retry Keys
- Browser File Downloader
- Demo Seed Tests
- Project Contract Docs
- Phase 9 Visual Concepts
- Phase 0 Skeleton Concepts
- Phase 3 Trip Concepts
- Phase 5 Passenger Concepts
- Panel Links and Localizer
- Audit Log Entity
- Phase 6 Cancellation Concepts
- Discounts and Entrance Animations
- Trip Day Picker
- PDF and Refund Libraries
- Home Page
- Trip Summary Row
- Tilted Map Projection
- Black-Box Test Script
- PNR Generator
- Phase 2 Fleet Concepts
- Turkey Map Pipeline
- Cancellation Transactions
- My Bookings Page
- Company Isolation Tests
- Text Normalization
- Append-Only Audit Design
- Exclusive Refresh Lock
- Trip Fields Component
- Trip Form Base
- Map Click Selection
- Auth Handler Tests
- App Router
- Instructor Evaluation
- Demo Scenarios
- HTTP Current User
- Trip Dates Endpoint
- Error Kinds
- Company Entity Tests
- Company Mark Badges
- Active Admin Authorization
- Phase 7 Audit Concepts
- Bulk Trips and Errors
- Bookings Controller
- Week Row Projection
- Bus Type Seat
- Trip Date Card
- Date Strip Script
- Phase 13 Seat Map
- Phase 9 Palettes
- API Address Resolution
- Panel Navigation
- SQLite Pragma Interceptor
- Turkey Map Source
- Session Manager Core
- Seat Layout Grid
- Charge Outcome
- Phase 8-9 Doc Links
- Security Headers Middleware
- Contract Validation Tests
- Trip Search Query
- Register Form
- Password Rules
- Auth Message Handler
- Not Found Page
- Booking Reference
- Change Password Form
- Search Box Concepts
- Login Form
- Daytime Hero Photo
- App Exception Tests
- Mutation Test Script
- Ticket Refund Endpoint
- API JSON Options
- Favicon
- Night Hero Photo
- Bus Front Icon

## God Nodes (most connected - your core abstractions)
1. `BusTicketApiFactory` - 72 edges
2. `AppDbContext` - 62 edges
3. `BusTicket.Contracts.Common` - 59 edges
4. `BusTicket.Domain.Common` - 56 edges
5. `BusTicketApi` - 52 edges
6. `BusTicket.IntegrationTests.Infrastructure` - 51 edges
7. `Trip` - 50 edges
8. `DateOnly` - 49 edges
9. `System.Net` - 48 edges
10. `BusTicket.Application.Abstractions` - 47 edges

## Surprising Connections (you probably didn't know these)
- `BEGIN IMMEDIATE write-lock transactions` --semantically_similar_to--> `Manual Version concurrency token (double-sell protection)`  [INFERRED] [semantically similar]
  docs/architecture.md → PLAN.md
- `Phase 13 - Fluid interface and premium sign-in` --references--> `Theme system (theme.js, BrowserThemeStore, light/dark palettes)`  [INFERRED]
  CLAUDE.md → docs/architecture.md
- `Known issue: crash after charge leaves no Payment record (no reconciliation)` --conceptually_related_to--> `Claim -> pay -> confirm purchase flow`  [INFERRED]
  docs/known-issues.md → PLAN.md
- `Open decision: Blazor-API DTO sharing (Contracts project / NSwag / manual copy)` --references--> `BusTicket.Contracts (HTTP contract: DTOs, ErrorCodes, ContractLimits)`  [INFERRED]
  PLAN.md → docs/architecture.md
- `DatabaseInitializer (WAL, migrations, startup seeding order)` --references--> `Demo data seed (DemoDataSeeder: 3 companies, regional lines, 2,338 trips)`  [EXTRACTED]
  docs/architecture.md → README.md

## Import Cycles
- None detected.

## Hyperedges (group relationships)
- **Clean Architecture layers with inward project references** — plan_clean_architecture, plan_busticket_domain, plan_busticket_application, plan_busticket_infrastructure, plan_busticket_api, plan_busticket_web, docs_architecture_busticket_contracts [EXTRACTED 1.00]
- **Purchase flow: idempotency, rule check, claim, pay, confirm, sweeper safety net** — docs_architecture_bookingservice, plan_idempotency, plan_seatselectionpolicy, plan_tx1_seat_claim, plan_ipaymentgateway, plan_tx2_confirm_guard, plan_booking_sweeper [EXTRACTED 1.00]
- **Public trip queries sharing the BookableTrips on-sale rule** — docs_architecture_bookabletrips, readme_get_api_trips, readme_get_api_trips_dates, readme_get_api_trips_routes, readme_get_api_trips_offers, readme_get_api_trips_connections [EXTRACTED 1.00]
- **Phase 4 Seat Purchase Flow** — docs_phase_4_booking_service, docs_phase_4_seat_selection_policy, docs_phase_4_seat_claims, docs_phase_4_tx1_tx2, docs_phase_4_payment_gateway, docs_phase_4_compensation_refund, docs_phase_4_booking_sweeper, docs_phase_4_idempotency_key [EXTRACTED 1.00]
- **Refresh Token Rotation and Client Session Lifecycle** — docs_phase_1_refresh_token_entity, docs_phase_1_token_family_revocation, docs_phase_1_revokedatutc_concurrency_token, docs_phase_5_session_manager, docs_phase_5_single_flight_refresh, docs_phase_5_token_storage, docs_phase_5_auth_message_handler [INFERRED 0.85]
- **SQLite Concurrency Defense in Depth** — docs_phase_0_wal_busy_timeout, docs_phase_0_concurrency_conflict_safety_net, docs_phase_3_trip_seat, docs_phase_3_begin_immediate_conflict_check, docs_phase_4_write_skew_prevention, docs_phase_4_active_ticket_unique_index, docs_phase_4_tx1_tx2 [INFERRED 0.85]
- **Yolcu bilet iptali uctan uca akisi** — src_busticket_web_pages_bookingdetail, docs_phase_6_busticketapi, docs_phase_6_ticketscontroller, docs_phase_6_ticketservice, docs_phase_6_refundpolicy, docs_phase_6_ticket_cancel, docs_phase_6_tripseat_vacate, docs_phase_6_refund_forticket, docs_phase_6_refundexecutor, docs_phase_6_ipaymentgateway [EXTRACTED 1.00]
- **Ayni SaveChanges icinde ekleme-only audit yazimi** — docs_phase_7_auditsavechangesinterceptor, docs_phase_7_auditpolicy, docs_phase_7_auditcompanyresolver, docs_phase_7_auditlog, docs_phase_7_audit_triggers [EXTRACTED 1.00]
- **API acilisinda veritabani hazirligi ve demo seed** — docs_phase_8_initializedatabaseasync, docs_phase_8_databaseinitializer, docs_phase_8_identityseeder, docs_phase_8_demodataseeder, docs_phase_8_democatalog, docs_phase_8_addconfirmedbooking [EXTRACTED 1.00]
- **Public trip endpoints sharing the search's BookableTrips on-sale rule** — docs_phase_10_bookabletrips, docs_phase_10_get_api_trips_dates, docs_phase_11_get_api_trips_routes, docs_phase_11_get_api_trips_offers, docs_phase_12_get_api_trips_connections, docs_phase_10_tripsearchservice [EXTRACTED 1.00]
- **3D Turkey map pipeline: Natural Earth conversion to projected scene to labeled SVG** — docs_phase_11_build_turkey_map, docs_phase_11_turkey_json, docs_phase_11_turkeymapsource, docs_phase_11_mapscene, docs_phase_11_tiltedprojection, docs_phase_11_pinlayout, docs_phase_11_routemapview, src_busticket_web_components_turkeymap, src_busticket_web_components_routeexplorer [EXTRACTED 1.00]
- **UI logic pulled out of Blazor components into unit-testable plain classes (component tests out of scope, PLAN section 11)** — docs_phase_10_tripdatecard, docs_phase_10_tripdatewindow, docs_phase_11_routemapview, docs_phase_11_pinlayout, docs_phase_12_searchdate, docs_phase_12_mapclick, docs_phase_13_seatmapshape, docs_phase_13_passwordrules [INFERRED 0.85]

## Communities (196 total, 30 thin omitted)

### Community 0 - "Auth and Company Test Helpers"
Cohesion: 0.06
Nodes (16): ChangePasswordRequest, CreateCompanyRequest, UpdateCompanyRequest, CorsTests, AuthorizationTests, ChangePasswordTests, LoginTests, RefreshTokenTests (+8 more)

### Community 1 - "Trip Integration Tests"
Cohesion: 0.10
Nodes (15): PagedResult, CreateTripsBulkRequest, TripDateDto, TripSummaryDto, DateOnly, TripTestHelpers, Ct, Json (+7 more)

### Community 2 - "Shared Contract Namespaces"
Cohesion: 0.05
Nodes (26): BusTicket.Web, BusTicket.Web.Components, BusTicket.Web.Layout, BusTicket.Web.Auth, BusTicket.Web.Purchase, BusTicket.Contracts.Common, BusTicket.Web.Api, BusTicket.Web.Tickets (+18 more)

### Community 3 - "Booking Integration Tests"
Cohesion: 0.10
Nodes (14): BookingDto, CreateBookingRequest, IdempotencyTests, PurchaseTests, InvalidRequests, CompensationTests, SweeperTests, BookingTestHelpers (+6 more)

### Community 4 - "Web Client Test Doubles"
Cohesion: 0.06
Nodes (19): ApiException, Code, Dates, FieldErrors, SeatNumbers, Status, ErrorMessages, MappedCodes (+11 more)

### Community 5 - "Domain and Infrastructure Imports"
Cohesion: 0.07
Nodes (20): BusTicket.Infrastructure.BackgroundJobs, BusTicket.Infrastructure.Payments, BusTicket.Domain.Trips, BusTicket.Application.Tickets, BusTicket.Infrastructure.Identity, BusTicket.UnitTests.Tickets, BusTicket.Application.Abstractions, BusTicket.Infrastructure.Persistence.Configurations (+12 more)

### Community 6 - "Text Formatting Unit Tests"
Cohesion: 0.06
Nodes (11): PlateNumbers, ReturnUrl, RouteEnd, Destination, Origin, TurkishGrammar, PlateNumbersTests, ReturnUrlTests (+3 more)

### Community 7 - "Integration Test Infrastructure"
Cohesion: 0.13
Nodes (13): BusTicket.IntegrationTests.Trips, BusTicket.IntegrationTests.Fleet, BusTicket.IntegrationTests.Tickets, BusTicket.IntegrationTests.Infrastructure, BusTicket.Contracts.Auth, BusTicket.IntegrationTests.Auth, BusTicket.IntegrationTests.Companies, BusTicket.IntegrationTests.Api (+5 more)

### Community 8 - "Audit Draft Collection"
Cohesion: 0.05
Nodes (33): AuditCompanyResolver, AuditLookups, BookingTrip, BusTypeCompany, PaymentBooking, RoleNames, TripCompany, UserCompany (+25 more)

### Community 9 - "Web BusTicketApi Client"
Cohesion: 0.10
Nodes (3): BusTicketApi, QueryString, QueryStringTests

### Community 10 - "Audit Viewer and Text"
Cohesion: 0.06
Nodes (24): AuditLogMapping, AuditViewer, IsPlatform, Platform, AuditActorDto, AuditActorKindDto, Anonymous, CompanyAdmin (+16 more)

### Community 11 - "Ticket DTO Mapping"
Cohesion: 0.07
Nodes (30): ContractMapping, BookingStatusDto, Confirmed, Failed, PendingPayment, BookingTripDto, RefundReasonDto, Compensation (+22 more)

### Community 12 - "Seat Selection and Passengers"
Cohesion: 0.07
Nodes (25): PassengerRequest, SeatAvailability, Available, Unavailable, SeatMapDto, SeatMapSeatDto, SeatMapShape, PassengerEntry (+17 more)

### Community 13 - "Controller HTTP Attributes"
Cohesion: 0.09
Nodes (8): AuthController, IAuthService, LogoutRequest, RefreshRequest, AuthorizationTestController, CurrentUserView, ErrorTestController, ValidateRequest

### Community 14 - "Persistence Convention Tests"
Cohesion: 0.06
Nodes (23): TempSqliteDatabase, ConnectionString, FilePath, CompanyIsolationTests, Widget, CompanyId, Id, Name (+15 more)

### Community 15 - "Company Management Service"
Cohesion: 0.11
Nodes (10): AdminCompaniesController, IIdentityService, CompanyService, ICompanyService, CompanyAdminDto, CompanyDto, CreateCompanyAdminRequest, TestUser (+2 more)

### Community 16 - "Core Entity Configurations"
Cohesion: 0.06
Nodes (34): ICompanyOwned, CompanyId, Company, Id, IsActive, Name, NormalizedName, Bus (+26 more)

### Community 17 - "Ticket Cancellation Service"
Cohesion: 0.08
Nodes (19): TicketsController, CurrentUserExtensions, ICurrentUser, CompanyId, IpAddress, IsAuthenticated, Role, UserId (+11 more)

### Community 18 - "Seat Layout Editor"
Cohesion: 0.13
Nodes (12): SeatDto, EditorSeat, SeatLayoutEditor, Columns, PendingSeat, Rows, SeatCount, Seats (+4 more)

### Community 19 - "Company Trip Service"
Cohesion: 0.11
Nodes (11): CompanyTripsController, ITripService, TripService, BulkCreateTripsResultDto, CompanyTripDto, CompanyTripQuery, DateFrom, DateTo (+3 more)

### Community 20 - "EF Core Migrations"
Cohesion: 0.08
Nodes (11): CompanyIsolation, InitialCreate, AddIdentityAndRefreshTokens, AddCompaniesAndFleet, AddCitiesAndTrips, AddBookingsAndPayments, AddAuditLogs, AddTripListPrice (+3 more)

### Community 21 - "Solution Projects"
Cohesion: 0.07
Nodes (30): Microsoft.AspNetCore.Authentication.JwtBearer, Microsoft.AspNetCore.Components.Authorization, Microsoft.AspNetCore.Components.WebAssembly, Microsoft.AspNetCore.Components.WebAssembly.DevServer, Microsoft.AspNetCore.Identity.EntityFrameworkCore, Microsoft.AspNetCore.Mvc.Testing, Microsoft.AspNetCore.OpenApi, Microsoft.EntityFrameworkCore (+22 more)

### Community 22 - "Identity and Auth Service"
Cohesion: 0.12
Nodes (4): AuthService, RefreshTokenLifetime, AuthUser, IdentityService

### Community 23 - "EF Core Namespace Imports"
Cohesion: 0.16
Nodes (4): BusTicket.Infrastructure.Persistence, BusTicket.IntegrationTests.Persistence, BusTicket.Infrastructure.Persistence.Conventions, BusTicket.Infrastructure.Persistence.Migrations

### Community 24 - "Fleet and PDF Domain Files"
Cohesion: 0.08
Nodes (9): BusTicket.UnitTests.Trips, BusTicket.UnitTests.Companies, BusTicket.UnitTests.Common, BusTicket.Domain.Common, BusTicket.Infrastructure.Tickets, BusTicket.Domain.Fleet, BusTicket.UnitTests.Fleet, BusTicket.UnitTests.Bookings (+1 more)

### Community 25 - "Identity Seeding and DbContext"
Cohesion: 0.07
Nodes (27): RefreshTokenOptions, Lifetime, LifetimeDays, ApplicationUser, CompanyId, CreatedAtUtc, FullName, IsActive (+19 more)

### Community 26 - "API Controller Imports"
Cohesion: 0.11
Nodes (8): BusTicket.Application, BusTicket.Api.Auth, BusTicket.Api.Middleware, BusTicket.Api.Extensions, BusTicket.Api.Controllers, BusTicket.Infrastructure, Microsoft.AspNetCore.Authorization, Policies

### Community 27 - "Refresh Token Rotation"
Cohesion: 0.11
Nodes (16): PaymentOptions, Timeout, TimeoutSeconds, RefreshToken, CreatedAtUtc, CreatedByIp, ExpiresAtUtc, FamilyId (+8 more)

### Community 28 - "Purchase Flow Concepts"
Cohesion: 0.10
Nodes (25): BookingService, DatabaseInitializer (WAL, migrations, startup seeding order), PurchaseAttempt (client Idempotency-Key management), RefundExecutor (two-phase refund), SeatClaims.Claim (Pending + neighbour Touch), SqlitePragmaInterceptor (busy_timeout 5000 ms), Booking entity, BookingStatus enum (PendingPayment, Confirmed, Failed) (+17 more)

### Community 29 - "API Factory and Error Tests"
Cohesion: 0.08
Nodes (19): ErrorHandlingTests, HealthEndpointTests, IdentitySeedTests, RateLimitTests, SecurityHeadersTests, PnrTests, CompanyDeactivationTests, BusTicketApiFactory (+11 more)

### Community 30 - "Bus Service"
Cohesion: 0.14
Nodes (9): CompanyBusesController, BusService, IBusService, BusDto, UpdateBusRequest, BusForm, BusTypeId, IsActive (+1 more)

### Community 31 - "Audit Log Service"
Cohesion: 0.13
Nodes (15): AdminAuditLogsController, CompanyAuditLogsController, AuditLogService, IAuditLogService, AdminAuditLogQuery, CompanyId, AuditLogDto, AuditLogQuery (+7 more)

### Community 32 - "Booking Service Purchase"
Cohesion: 0.16
Nodes (6): BookingService, PurchaseResult, AppException, Code, Extensions, Kind

### Community 33 - "Bus Type Edit Page"
Cohesion: 0.06
Nodes (30): route:/firma/otobus-tipleri/{BusTypeId:guid}, route:/firma/otobus-tipleri/yeni, SeatLayoutGrid, ApplyPreset, OnGridChanged, OnParametersSetAsync, PairNeighbours, DataAnnotationsValidator (+22 more)

### Community 34 - "Company Buses Page"
Cohesion: 0.07
Nodes (28): MudSwitch, route:/firma/otobusler, DeleteAsync, LoadAsync, OnInitializedAsync, BusDto, BusTypeSummaryDto, DataAnnotationsValidator (+20 more)

### Community 35 - "Bus Type Service"
Cohesion: 0.17
Nodes (7): CompanyBusTypesController, BusTypeService, IBusTypeService, BusTypeDto, BusTypeSummaryDto, SaveBusTypeRequest, TestFleet

### Community 36 - "Route Explorer Component"
Cohesion: 0.07
Nodes (26): RoutePick, MapClick, CityName, LoadOffersAsync, LoadRoutesAsync, OfferAccessibleName, OfferHref, OnInitializedAsync (+18 more)

### Community 37 - "Payment Entity"
Cohesion: 0.13
Nodes (10): Payment, Amount, BookingId, CreatedAtUtc, FailureCode, GatewayReference, Id, Status (+2 more)

### Community 38 - "City and Connection Queries"
Cohesion: 0.12
Nodes (12): CitiesController, Roles, All, CityService, ICityService, AuditNames, Entities, CityDto (+4 more)

### Community 39 - "Company Detail Page"
Cohesion: 0.07
Nodes (27): MudDivider, route:/yonetim/firmalar/{CompanyId:guid}, CreateAdminAsync, LoadAsync, OnParametersSetAsync, CompanyAdminDto, DataAnnotationsValidator, EditForm (+19 more)

### Community 40 - "Seat Claim Domain Rules"
Cohesion: 0.14
Nodes (7): SeatClaims, DomainException, Code, Details, SeatClaimsTests, TripSeatTransitionTests, SeatVacateAndTripCancelTests

### Community 41 - "Auth and Audit Namespaces"
Cohesion: 0.11
Nodes (9): BusTicket.Application.Auth, BusTicket.UnitTests.Auth, BusTicket.Infrastructure.Audit, BusTicket.Domain.Auth, BusTicket.Contracts.Audit, BusTicket.Domain.Audit, BusTicket.UnitTests.Audit, BusTicket.Application.Audit (+1 more)

### Community 42 - "Turkey Time Display"
Cohesion: 0.15
Nodes (3): Display, DisplayTests, DaysLaterTests

### Community 43 - "Infrastructure DI Setup"
Cohesion: 0.09
Nodes (14): IClock, UtcNow, ISecurityAuditLog, SecurityAuditLog, DependencyInjection, DatabaseInitializer, SqliteConnectionStrings, SystemClock (+6 more)

### Community 44 - "Trip Booking Page"
Cohesion: 0.07
Nodes (26): route:/sefer/{TripId:guid}, SeatMap, BuyAsync, IsNameValid, OnParametersSetAsync, AuthenticationState, Authorized, AuthorizeView (+18 more)

### Community 45 - "Web Auth API"
Cohesion: 0.17
Nodes (11): RegisterRequest, AuthResponse, UserInfo, AuthApi, IAuthApi, FakeAuthApi, ExpiresAtUtc, LogoutCalls (+3 more)

### Community 46 - "Booking Aggregate"
Cohesion: 0.12
Nodes (16): Booking, ConfirmedAtUtc, CreatedAtUtc, FailureCode, Id, IdempotencyKey, Pnr, RequestHash (+8 more)

### Community 47 - "DbContext Abstraction and Cities"
Cohesion: 0.08
Nodes (22): IApplicationDbContext, AuditLogs, Bookings, Buses, BusTypes, ChangeTracker, Cities, Companies (+14 more)

### Community 48 - "Bulk Trips Page"
Cohesion: 0.08
Nodes (25): AuthMessageHandler, MudCheckBox, route:/firma/seferler/toplu, OnInitializedAsync, BusDto, CityDto, DataAnnotationsValidator, EditForm (+17 more)

### Community 49 - "Register Page and AuthLayout"
Cohesion: 0.08
Nodes (22): route:/kayit, OnInitialized, HeroScene, LayoutComponentBase, MudIcon, readonly, OnInitializedAsync, AuthenticationState (+14 more)

### Community 50 - "Fleet API Tests"
Cohesion: 0.18
Nodes (5): CreateBusRequest, BusApiTests, BusTypeApiTests, FleetIsolationTests, FleetTestHelpers

### Community 51 - "Map Scene Geometry"
Cohesion: 0.13
Nodes (9): MapScene, Anchors, Box, Outline, Projection, ProvincePaths, ViewBox, ScreenPoint (+1 more)

### Community 52 - "Password Change Components"
Cohesion: 0.08
Nodes (19): MudBlazor, TurkishMudLocalizer, route:/hesap/parola, CheckClass, MudIcon, MudTextField, Toggle, ChangeAsync (+11 more)

### Community 53 - "Themes and Hero Video"
Cohesion: 0.11
Nodes (15): wwwroot/css/app.css (tema degiskenleri), Derin baglanti duzeltmesi (<base> theme.js'den once), BusFront (SVG direksiyon ve On yonu), ffmpeg (gecici, repoda yok), Cam ust cubuk (ana sayfada en ustte seffaf), media/hero-day.mp4 (Kaputas kiyi yolu, Pexels), media/hero-night.mp4 (gece otoyol drone klibi, Pexels), Hero fotografi (thecurlyone / Unsplash, 2. tur, kaldirildi) (+7 more)

### Community 54 - "Main Layout and App Bar"
Cohesion: 0.08
Nodes (23): MudAppBar, MudDialogProvider, MudLayout, MudMainContent, MudMenu, MudMenuItem, MudPopoverProvider, MudSnackbarProvider (+15 more)

### Community 55 - "Enums and Value Converters"
Cohesion: 0.10
Nodes (15): BookingStatus, Confirmed, Failed, PendingPayment, PaymentStatus, Declined, Failed, Succeeded (+7 more)

### Community 56 - "Demo Catalog Seed"
Cohesion: 0.19
Nodes (11): DemoAccount, DemoBooking, DemoCatalog, Accounts, Bookings, Buses, BusTypes, Companies (+3 more)

### Community 57 - "Theme Preference Store"
Cohesion: 0.15
Nodes (8): BrowserThemeStore, Runtime, IThemeStore, ThemeMode, Dark, Light, ThemeModes, ThemeModesTests

### Community 58 - "Seat Layout Validation"
Cohesion: 0.20
Nodes (4): SeatDefinition, SeatLayout, SeatLayoutTests, TestLayouts

### Community 59 - "Recurring Trip Schedule"
Cohesion: 0.22
Nodes (3): RecurringSchedule, TripSchedule, TripScheduleTests

### Community 60 - "Search Form and Cities"
Cohesion: 0.09
Nodes (21): CitySearch, NoItemsTemplate, OnAfterRenderAsync, OnParametersSetAsync, CityDto, MudAlert, MudAutocomplete, MudButton (+13 more)

### Community 61 - "Company Trips Page"
Cohesion: 0.09
Nodes (22): route:/firma/seferler, CancelAsync, DeleteAsync, LoadAsync, OnInitializedAsync, CompanyTripDto, MudAlert, MudButton (+14 more)

### Community 62 - "Trip Status Rows"
Cohesion: 0.09
Nodes (22): TripRow, ArrivalUtc, BusId, BusPlateNumber, DepartureUtc, DestinationCityId, DestinationCityName, Id (+14 more)

### Community 63 - "Adjacent-Seat Gender Policy"
Cohesion: 0.21
Nodes (10): SeatRequest, SeatSelectionPolicy, SeatSelectionResult, IsAllowed, SeatSnapshot, Gender, Female, Male (+2 more)

### Community 64 - "Audit Log List"
Cohesion: 0.09
Nodes (22): ChangeValue, ClearRecord, LoadAsync, OnInitializedAsync, AuditLogDto, CompanyDto, MudAlert, MudButton (+14 more)

### Community 65 - "Trip Forms"
Cohesion: 0.17
Nodes (8): BulkTripForm, DateFrom, DateTo, Days, WeekDays, TripForm, DepartureDate, TripFormTests

### Community 66 - "Route Map View"
Cohesion: 0.14
Nodes (14): MapArc, MapPin, StemTop, ProvinceState, Deal, Destination, Origin, Plain (+6 more)

### Community 68 - "Refund Policy Tiers"
Cohesion: 0.14
Nodes (7): RefundPolicy, Default, Tiers, RefundTier, AuditLogRecordTests, RefundPolicyTests, BrokenSchedules

### Community 69 - "JWT and Refresh Sessions"
Cohesion: 0.14
Nodes (20): ActiveCompanyAdminHandler (CompanyAdmin policy), AuthService (register, login, rotation, reuse detection, logout, password change), IdentityService (IIdentityService adapter over UserManager/SignInManager), ISecurityAuditLog (lockout, refresh token reuse events), JwtAccessTokenIssuer (IAccessTokenIssuer, HS256), JwtAuthenticationStateProvider, SessionManager (in-memory access token, SemaphoreSlim + Web Locks), ApplicationUser (IdentityUser, Infrastructure) (+12 more)

### Community 70 - "Trip Search Service"
Cohesion: 0.16
Nodes (4): TripSearchService, TurkeyTime, Zone, TurkeyTimeTests

### Community 71 - "Payment Gateway"
Cohesion: 0.20
Nodes (11): ChargeRequest, ChargeResult, IPaymentGateway, PaymentGatewayException, RefundRequest, RefundResult, FakePaymentGateway, TestPaymentGateway (+3 more)

### Community 72 - "Demo Data Seeder"
Cohesion: 0.14
Nodes (11): DemoDataSeeder, DemoSeedOptions, Enabled, Password, DemoSeedOutcome, DatabaseNotEmpty, Disabled, NotDevelopment (+3 more)

### Community 73 - "Map Pin Layout"
Cohesion: 0.20
Nodes (8): LabelBox, BottomCenter, PinLayout, LabelHeight, PinPlacement, HasLabel, PinRequest, PinLayoutTests

### Community 74 - "Domain Entities Overview"
Cohesion: 0.15
Nodes (19): Phase 13 - Fluid interface and premium sign-in, AuthShell (shared sign-in / sign-up / password frame), SeatLayout.Validate (seat template rules), Bus entity (normalized unique plate), BusType entity (seat template), BusTypeSeat entity, City entity (Id = plate code), Company entity (+11 more)

### Community 75 - "Trip Edit Page"
Cohesion: 0.10
Nodes (20): route:/firma/seferler/{TripId:guid}, route:/firma/seferler/yeni, OnParametersSetAsync, BusDto, CityDto, DataAnnotationsValidator, EditForm, MudAlert (+12 more)

### Community 76 - "Platform Companies Page"
Cohesion: 0.10
Nodes (20): route:/yonetim/firmalar, CreateAsync, LoadAsync, OnInitializedAsync, CompanyDto, DataAnnotationsValidator, EditForm, MudAlert (+12 more)

### Community 77 - "Browser Session Storage"
Cohesion: 0.20
Nodes (6): BrowserSessionStorage, ISessionStorage, FakeSessionStorage, ExclusiveSections, RefreshToken, WritesOutsideLock

### Community 78 - "Trip Date Features"
Cohesion: 0.11
Nodes (19): Phase 10 - Trip Dates (Faz 10 - Sefer tarihleri), dates.js module, TripDateWindow, Phase 11 - 3D Turkey Map and Discounted Trips, Phase 12 - Search Box (cities with trips, calendar, Today/Tomorrow), SearchDate, CallAsync, DisposeAsync (+11 more)

### Community 79 - "JWT Options and Issuer"
Cohesion: 0.14
Nodes (9): AccessToken, IAccessTokenIssuer, JwtAccessTokenIssuer, JwtOptions, AccessTokenMinutes, Audience, Issuer, SigningKey (+1 more)

### Community 81 - "Ticket Entity"
Cohesion: 0.12
Nodes (16): Ticket, BookingId, CancelledAtUtc, Id, IsActive, PassengerGender, PassengerName, Price (+8 more)

### Community 82 - "Bus Type Entity"
Cohesion: 0.17
Nodes (8): BusType, CompanyId, Id, Name, NormalizedName, Seats, BusTests, BusTypeTests

### Community 83 - "Trip Seat Inventory"
Cohesion: 0.12
Nodes (14): TripSeat, AdjacentSeatNumber, BookingId, Column, Id, IsTaken, OccupantGender, Row (+6 more)

### Community 84 - "Map and Search Concepts"
Cohesion: 0.16
Nodes (19): Phase 10 - Trip dates (day strip), Phase 11 - 3D Turkey map and discounted trips, Phase 12 - Search box and regional lines, BookableTrips rule (active company, Scheduled, future departure), RouteExplorer (weekly routes and company price list), RouteNetworkCache / RouteNetwork (5-minute route list cache), SearchForm (search box), Trip.ListPrice discount (display only) (+11 more)

### Community 85 - "Phase 4 Purchase Concepts"
Cohesion: 0.23
Nodes (11): Strengths (architecture discipline, concurrency, resilient payment, security, documentation), Declined Payment Scenario (tok_declined test card), Server-side Adjacent Seat Rule and Seat Race Scenario, Phase 4 - Purchase (phase-4.md), BookingService.PurchaseAsync, BookingSweeper and BookingSweeperService (expire stale PendingPayment), IPaymentGateway and FakePaymentGateway (402 declined, 502 gateway error), PNR Generation (BookingReference, RandomPnrGenerator CSPRNG) (+3 more)

### Community 86 - "Phase 13 Motion Concepts"
Cohesion: 0.12
Nodes (17): prefers-reduced-motion support, Phase 13 - Fluid UI, Animations and Premium Sign-in, Scroll-driven animations (animation-timeline), theme.js (beginSwitch / endSwitch), ThemePreference / IThemeStore (BrowserThemeStore), Circular theme switch (View Transitions API), ArcClass, DotClass (+9 more)

### Community 87 - "Booking Detail and Downloads"
Cohesion: 0.11
Nodes (17): CORS: Content-Disposition expose, Ui/FileDownloader + js/download.js, route:/biletlerim/{Pnr}, CancelAsync, DownloadAsync, LoadAsync, OnParametersSetAsync, CompanyTag (+9 more)

### Community 88 - "Audit Log Integration Tests"
Cohesion: 0.19
Nodes (3): AuditLogTests, AuditTestHelpers, PassengerSession

### Community 89 - "PDF Ticket Generation"
Cohesion: 0.20
Nodes (7): ITicketPdfGenerator, TicketDocument, QrPayload, FakePaymentGatewayOptions, SimulatedDelayMilliseconds, QuestPdfTicketGenerator, TicketQrPayloadTests

### Community 90 - "Weekly Routes and Offers"
Cohesion: 0.20
Nodes (9): CompanyOfferDto, RouteOfferDto, TripRequestFormats, TripWeekDto, WeekOffersQuery, DestinationCityId, OriginCityId, WeekRoutesQuery (+1 more)

### Community 91 - "Refund Entity"
Cohesion: 0.12
Nodes (14): RefundStatus, Failed, Pending, Succeeded, Refund, Amount, CreatedAtUtc, Id (+6 more)

### Community 92 - "Concurrency Tests"
Cohesion: 0.20
Nodes (3): RefreshTokenCrypto, SeatConcurrencyTests, RefreshTokenCryptoTests

### Community 93 - "Phase 8 Startup Concepts"
Cohesion: 0.12
Nodes (16): BookingService, AuditCompanyResolver, AuditSaveChangesInterceptor, BusTypeService, CompanyBusTypesController, PlateNumbers (Format / Normalize), SeatLayout.EnsureValid / Validate, AddConfirmedBooking (seed rezervasyonlari) (+8 more)

### Community 94 - "API Launch Settings"
Cohesion: 0.12
Nodes (17): ASPNETCORE_ENVIRONMENT, applicationUrl, commandName, dotnetRunMessages, environmentVariables, launchBrowser, launchUrl, applicationUrl (+9 more)

### Community 95 - "Web Launch Settings"
Cohesion: 0.12
Nodes (17): ASPNETCORE_ENVIRONMENT, applicationUrl, commandName, dotnetRunMessages, environmentVariables, inspectUri, launchBrowser, applicationUrl (+9 more)

### Community 96 - "Trip Date Window"
Cohesion: 0.15
Nodes (8): TripDateWindow, CanGrow, End, Label, LastAfterGrowing, NextRange, NextRangeInWords, TripDateWindowTests

### Community 97 - "JWT Auth State Provider"
Cohesion: 0.18
Nodes (4): JwtAuthenticationStateProvider, JwtClaims, JwtClaimsTests, TestTokens

### Community 98 - "Audit Log Pages"
Cohesion: 0.12
Nodes (13): route:/firma/kayitlar, route:/yonetim/kayitlar, OnInitializedAsync, AuditLogList, MudText, PageTitle, PanelNav, OnInitializedAsync (+5 more)

### Community 99 - "Plan Decisions and Demo"
Cohesion: 0.12
Nodes (15): BusTicketApi (Blazor HTTP client), PDF ticket download via fetch + blob (download.js), QuestPdfTicketGenerator (PDF + QR ticket), Known issues and limitations, Known issue: demo data covers a fixed 14-day window, CORS limited to the Blazor origin (Cors:AllowedOrigins), Open decision: Blazor-API DTO sharing (Contracts project / NSwag / manual copy), ITicketPdfGenerator (+7 more)

### Community 100 - "Public Trip Endpoints"
Cohesion: 0.20
Nodes (16): BusTicketApi client, ContractLimits, GET api/trips/dates, TripDateDto, TripDateQuery, TripsController, TripSearchService, TurkeyTime (+8 more)

### Community 101 - "Login Page"
Cohesion: 0.12
Nodes (16): route:/giris, LoginAsync, OnInitializedAsync, AuthenticationState, AuthShell, ChildContent, DataAnnotationsValidator, EditForm (+8 more)

### Community 103 - "Booking Sweeper"
Cohesion: 0.16
Nodes (9): BookingSweeperOptions, Enabled, Interval, IntervalSeconds, PendingTimeout, PendingTimeoutSeconds, BookingSweeper, IBookingSweeper (+1 more)

### Community 104 - "Form Validation Contracts"
Cohesion: 0.14
Nodes (8): BusTypeNameForm, Name, CompanyAdminForm, Email, FullName, Password, CompanyForm, Name

### Community 105 - "Project Layers"
Cohesion: 0.20
Nodes (13): AppException and ErrorKind, BusTicket.Contracts (HTTP contract: DTOs, ErrorCodes, ContractLimits), BusTicket.Web.Tests project, ErrorMessages (error code -> Turkish text in Blazor), GlobalExceptionHandler (ErrorKind -> HTTP ProblemDetails), TempSqliteDatabase (per-class temp SQLite file), BusTicket.Api project, BusTicket.Application project (+5 more)

### Community 106 - "API CORS and Rate Limits"
Cohesion: 0.12
Nodes (7): CorsExtensions, JsonExtensions, OpenApiExtensions, AuthRateLimitOptions, PermitLimit, WindowSeconds, RateLimitingExtensions

### Community 107 - "Phase 1 Identity Concepts"
Cohesion: 0.24
Nodes (10): Black-box HTTP Testing (B01-B32, Invoke-BlackBoxTests.ps1), Session Scenario (silent refresh, password change, logout, open redirect), Phase 1 - Identity (phase-1.md), AuthService (register, login, refresh, logout, change password), IdentitySeeder (roles and first PlatformAdmin), JwtAccessTokenIssuer (HS256, 15-minute JWT), IP-based Auth Rate Limiting (429 rate_limited, Retry-After), RefreshTokenCrypto (32 random bytes, base64url, SHA-256 hash) (+2 more)

### Community 108 - "Phase 7 Admin Concepts"
Cohesion: 0.15
Nodes (13): Coken sureçte Pending kalan iade (bilinen eksik), Tickets/TicketActions, Faz 7 — Yonetici arayuzu ve audit, AuditLogList, AuditNames (Contracts), AuditText, Ui/CitySearch, Firma paneli (Pages/CompanyPanel) (+5 more)

### Community 109 - "Bus Types Page"
Cohesion: 0.12
Nodes (13): MudTooltip, route:/firma/otobus-tipleri, DeleteAsync, LoadAsync, OnInitializedAsync, BusTypeSummaryDto, MudAlert, MudButton (+5 more)

### Community 110 - "Search Results Page"
Cohesion: 0.12
Nodes (15): route:/seferler, FillStyle, GoToPage, MeterClass, OnParametersSetAsync, CompanyTag, MudAlert, MudButton (+7 more)

### Community 111 - "Refund Policy Options"
Cohesion: 0.27
Nodes (8): RefundPolicyOptions, Tiers, RefundPolicyOptionsValidator, RefundTierOptions, HoursBeforeDeparture, RatePercent, RefundPolicyOptionsTests, BrokenTiers

### Community 112 - "Turkey Map Data"
Cohesion: 0.23
Nodes (4): ProvinceShape, TurkeyMapData, RealMapTests, TestMaps

### Community 113 - "Global Exception Handler"
Cohesion: 0.21
Nodes (3): ProblemDetailsExtensions, ClassifiedError, GlobalExceptionHandler

### Community 114 - "Purchase Retry Keys"
Cohesion: 0.30
Nodes (4): PurchaseAttempt, PurchaseAttemptTests, DefiniteAnswers, UnknownOutcomes

### Community 115 - "Browser File Downloader"
Cohesion: 0.17
Nodes (6): DownloadedFile, DisposeAsync, OnAfterRenderAsync, IJSObjectReference, BrowserFileDownloader, IFileDownloader

### Community 117 - "Project Contract Docs"
Cohesion: 0.22
Nodes (8): CLAUDE.md - BusTicket Claude Code working rules, Architecture document (layers, flows, reasons), AppDbContext (EF Core + SQLite), Domain model (ER diagram of PLAN section 4), PLAN.md - BusTicket project plan (contract), Passenger role, Phase 0 - Skeleton, README.md - BusTicket setup, run, API and demo guide

### Community 118 - "Phase 9 Visual Concepts"
Cohesion: 0.20
Nodes (12): Phase 9 - Visual refresh (themes, video hero, glass app bar), Glass app bar (appbar.js, html[data-at-top]), HeroScene video hero (intro.js), Theme system (theme.js, BrowserThemeStore, light/dark palettes), TurkishMudLocalizer, Known issue: CSP in meta tag cannot enforce frame-ancestors, Known issue: refresh token in localStorage (XSS exposure), Known issue: framework files published without fingerprints (+4 more)

### Community 119 - "Phase 0 Skeleton Concepts"
Cohesion: 0.19
Nodes (8): Scalability Limits (SQLite single writer, single-instance sweeper, connections scan), Phase 0 - Skeleton (phase-0.md), Central Package Management (Directory.Packages.props, TreatWarningsAsErrors), GlobalExceptionHandler (ProblemDetails with code), GET /health Endpoint (EF Core DB check), IApplicationDbContext, MudBlazor UI Library, .NET 10 SDK pinned via global.json

### Community 120 - "Phase 3 Trip Concepts"
Cohesion: 0.26
Nodes (9): Single and Bulk Trip Scenario (all-or-nothing conflicts), Trip Search Scenario (city lists, day strip, calendar, Next 30 days), Phase 3 - Trip (phase-3.md), 81 Cities Keyed by Plate Code (HasData seed), Trip Entity (Schedule, Reschedule), TripSeat (Version concurrency token), TripService (company trip list, single/bulk create, edit, delete), TurkeyTime (Istanbul to UTC conversion, day ranges) (+1 more)

### Community 121 - "Phase 5 Passenger Concepts"
Cohesion: 0.27
Nodes (4): Phase 5 - Blazor Passenger Flow (phase-5.md), AuthMessageHandler (401, refresh, retry once), SeatSelection (Web seat picking and passenger entries), SessionManager (restore, refresh, logout)

### Community 122 - "Panel Links and Localizer"
Cohesion: 0.18
Nodes (7): MudBlazor, PanelLink, PanelLinks, Company, Platform, TurkishMudLocalizer, TurkishMudLocalizerTests

### Community 123 - "Audit Log Entity"
Cohesion: 0.15
Nodes (11): AuditLog, Action, ChangesJson, CompanyId, EntityId, EntityName, Id, IpAddress (+3 more)

### Community 124 - "Phase 6 Cancellation Concepts"
Cohesion: 0.19
Nodes (11): BEGIN IMMEDIATE write-lock transactions, PersistenceConventions (UtcDateTimeConverter, KurusConverter), TicketService (refund quote, cancel), TripCancellationService, TripSchedule.Generate / FindConflicts, TurkeyTime (Europe/Istanbul <-> UTC conversion), IClock (SystemClock, always UTC), Phase 6 - Cancellation and refund (+3 more)

### Community 125 - "Discounts and Entrance Animations"
Cohesion: 0.15
Nodes (12): Display.MoneyShort, Pages/Search.razor (seferler results page), TripDateCard, Migration 20261208123812_AddTripListPrice, AuditPolicy, CK_Trips_ListPriceAbovePrice, DemoCatalog seed data, Display.DiscountPercent / DiscountLabel (+4 more)

### Community 126 - "Trip Day Picker"
Cohesion: 0.15
Nodes (11): PickerActions, AsDateTime, DayClass, LoadMonthAsync, OnParametersSetAsync, PickAsync, PickDayAsync, Pressed (+3 more)

### Community 127 - "PDF and Refund Libraries"
Cohesion: 0.17
Nodes (11): Faz 6 — İptal/iade, Net.Codecrete.QrCodeGenerator, PDFsharp 6.x (elenen), QRCoder (elenen), QuestPDF (Community License), QuestPdfTicketGenerator, RefundPolicy, RefundPolicyOptions / RefundPolicyOptionsValidator (+3 more)

### Community 129 - "Home Page"
Cohesion: 0.15
Nodes (12): route:/, RouteExplorer, AuthorizeView, HeroScene, MudAlert, MudButton, MudIcon, MudLink (+4 more)

### Community 130 - "Trip Summary Row"
Cohesion: 0.15
Nodes (13): SummaryRow, ArrivalUtc, AvailableSeatCount, CompanyName, DepartureUtc, DestinationCityId, DestinationCityName, ListPrice (+5 more)

### Community 131 - "Tilted Map Projection"
Cohesion: 0.19
Nodes (7): TiltedProjection, CameraDistance, CenterX, CenterY, Squash, TiltDegrees, TiltedProjectionTests

### Community 132 - "Black-Box Test Script"
Cohesion: 0.24
Nodes (6): Call(), Find-Trips(), Get-Seat(), Get-Seats(), Login(), Send()

### Community 133 - "PNR Generator"
Cohesion: 0.26
Nodes (3): IPnrGenerator, RandomPnrGenerator, TestPnrGenerator

### Community 134 - "Phase 2 Fleet Concepts"
Cohesion: 0.33
Nodes (6): Bus Type Editor Scenario (layouts, pairing, renumbering), Buses Scenario (plate normalization, delete guard), Platform Panel Scenario (companies, company admins), Phase 2 - Company and Fleet (phase-2.md), Company Entity (deactivation closes the company), CompanyService, BusTypeService and BusService

### Community 135 - "Turkey Map Pipeline"
Cohesion: 0.24
Nodes (11): TripDatesTests (integration), build-turkey-map.cs converter tool, Douglas-Peucker simplification, MapScene, Natural Earth 1:10m Admin 1 dataset, PinLayout, RouteMapView, TiltedProjection (+3 more)

### Community 136 - "Cancellation Transactions"
Cohesion: 0.26
Nodes (11): 6 eszamanli iptal testi (§11 kaniti), IPaymentGateway.RefundAsync, Refund.ForTicket, RefundExecutor, Refunds.TicketId unique index, Koltuk Version concurrency token, Ticket.CancelByPassenger / CancelByCompany, ticket_not_active (409) (+3 more)

### Community 137 - "My Bookings Page"
Cohesion: 0.17
Nodes (11): route:/biletlerim, OnInitializedAsync, BookingDto, CompanyTag, MudAlert, MudButton, MudIcon, MudSimpleTable (+3 more)

### Community 138 - "Company Isolation Tests"
Cohesion: 0.35
Nodes (6): AppDbContextIsolationTests, Ct, StubCurrentUser, IpAddress, IsAuthenticated, UserId

### Community 139 - "Text Normalization"
Cohesion: 0.25
Nodes (3): BookingRequestHash, TextNormalizer, BookingRequestHashTests

### Community 140 - "Append-Only Audit Design"
Cohesion: 0.18
Nodes (10): Tablo yeniden kurulumunda tetikleyicilerin kaybolmasi (bilinen eksik), TR_AuditLogs_NoUpdate / TR_AuditLogs_NoDelete, AuditLog, AuditLogControllers (api/company/audit-logs, api/admin/audit-logs), AuditLogMapping, AuditLogService, AuditViewer, AuthService (+2 more)

### Community 142 - "Trip Fields Component"
Cohesion: 0.18
Nodes (10): MudTimePicker, BusDto, CityDto, MudAutocomplete, MudGrid, MudItem, MudNumericField, MudSelect (+2 more)

### Community 143 - "Trip Form Base"
Cohesion: 0.18
Nodes (11): TripFormBase, BusId, DepartureTime, Destination, DurationHours, DurationMinutes, ListPrice, LocalDepartureTime (+3 more)

### Community 144 - "Map Click Selection"
Cohesion: 0.27
Nodes (3): MapClick, RoutePick, MapClickTests

### Community 146 - "App Router"
Cohesion: 0.20
Nodes (9): AuthorizeRouteView, Authorizing, FocusOnNavigate, Found, RedirectToLogin, Router, MudAlert, MudProgressLinear (+1 more)

### Community 147 - "Instructor Evaluation"
Cohesion: 0.40
Nodes (9): Instructor-style Evaluation (degerlendirme.md), Defense Questions and Where Answers Live, Large Files (app.css 3603 lines, BookingService 444, RouteExplorer 381), Missing Browser End-to-End UI Tests, No CI Pipeline or Coverage Measurement, Recommendations (CI, Playwright E2E, CSP as header, HttpOnly cookie via BFF, split files, Git LFS), Security Trade-offs (localStorage refresh token, meta-tag CSP, IP rate limit, lockout abuse), Suggested Grade 91/100 (+1 more)

### Community 148 - "Demo Scenarios"
Cohesion: 0.27
Nodes (10): Scope Creep (unplanned phases 9-12), Manual Demo Scenario (demo.md), Audit Logs Scenario (company and platform), Company Trip Cancellation Scenario (full refund), Demo Data (3 companies, 2338 trips, Anadolu Ekspres, Karadeniz Hatlari), PDF Ticket and Cancellation/Refund Scenario (90% / 50%), Seat Map Scenario (gender-restricted dashed seats), Theme, Hero Video and Reduced Motion Scenario (+2 more)

### Community 149 - "HTTP Current User"
Cohesion: 0.20
Nodes (8): HttpContextCurrentUser, CompanyId, HttpContext, IpAddress, IsAuthenticated, Principal, Role, UserId

### Community 150 - "Trip Dates Endpoint"
Cohesion: 0.24
Nodes (7): TripsController, ITripSearchService, TripDateQuery, Days, DestinationCityId, From, OriginCityId

### Community 151 - "Error Kinds"
Cohesion: 0.20
Nodes (9): ErrorKind, BusinessRule, Conflict, ExternalServiceFailure, Forbidden, NotFound, PaymentDeclined, Unauthorized (+1 more)

### Community 154 - "Active Admin Authorization"
Cohesion: 0.28
Nodes (3): ActiveCompanyAdminHandler, ActiveCompanyAdminRequirement, AuthorizationExtensions

### Community 155 - "Phase 7 Audit Concepts"
Cohesion: 0.25
Nodes (9): Append-only audit (TR_AuditLogs_NoUpdate / TR_AuditLogs_NoDelete triggers), AuditCompanyResolver (trip -> booking -> payment chain), AuditLogService and AuditViewer (audit reading), AuditPolicy (per-entity property allow-list), AuditSaveChangesInterceptor, SeatLayoutEditor (seat template editor), AuditLog entity, Known issue: audit triggers must be re-added if AuditLogs is rebuilt (+1 more)

### Community 156 - "Bulk Trips and Errors"
Cohesion: 0.22
Nodes (9): CompanyTripsController, ErrorMessages, trip_already_cancelled (409), Trip.Cancel, ApiException (Dates), bus_schedule_conflict (409, conflictingDates), GlobalExceptionHandler, TripSchedule (Generate / FindConflicts) (+1 more)

### Community 158 - "Week Row Projection"
Cohesion: 0.22
Nodes (9): WeekRow, CompanyId, CompanyName, DepartureUtc, DestinationCityId, DestinationCityName, FreeSeats, ListPrice (+1 more)

### Community 159 - "Bus Type Seat"
Cohesion: 0.25
Nodes (8): BusTypeSeat, AdjacentSeatNumber, BusTypeId, Column, Id, Row, SeatNumber, BusTypeSeatConfiguration

### Community 161 - "Date Strip Script"
Cohesion: 0.44
Nodes (8): behavior(), onKey(), reveal(), scroll(), show(), update(), watch(), watched

### Community 162 - "Phase 13 Seat Map"
Cohesion: 0.25
Nodes (7): FluidUiTests (web unit), PasswordRules, Seat map container query (.seat-stage), SeatLayoutGrid (admin bus type editor), SeatMapShape, OnParametersSet, BusFront

### Community 163 - "Phase 9 Palettes"
Cohesion: 0.25
Nodes (7): AuthShell, CompanyTag / Ui/CompanyMark, Ui/Display (SeatsLeft, FewSeatsLeft, DaysLater), Sabah (lagun-beyaz-pembe) ve gece (siyah-mor-altin) paletleri, 1. tur: Gece yolculugu (SVG silüet, Confetti, fx.js — kaldirildi), RouteLine, ThemeAndSeatsTests (ThemeModesTests, SeatsLeftTests)

### Community 165 - "Panel Navigation"
Cohesion: 0.25
Nodes (7): PanelLink, Dispose, OnInitialized, OnLocationChanged, OnParametersSet, MudIcon, Update

### Community 168 - "Session Manager Core"
Cohesion: 0.38
Nodes (3): SessionManager, Current, UserSession

### Community 169 - "Seat Layout Grid"
Cohesion: 0.29
Nodes (6): ClickAsync, EmptyLabel, Position, BusFront, SeatClass, SeatLabel

### Community 171 - "Phase 8-9 Doc Links"
Cohesion: 0.47
Nodes (6): Faz 8 — Cila, appbar-action (dar ekranda yalnizca simge), docs/demo.md (demo senaryosu), docs/known-issues.md, stack-on-mobile (dar ekranda kart gorunumu), Faz 9 — Gorsel yenileme

### Community 175 - "Trip Search Query"
Cohesion: 0.33
Nodes (6): TripSearchQuery, Date, DestinationCityId, OriginCityId, Page, Size

### Community 176 - "Register Form"
Cohesion: 0.33
Nodes (5): RegisterForm, ConfirmPassword, Email, FullName, Password

### Community 179 - "Not Found Page"
Cohesion: 0.40
Nodes (4): route:/not-found, MudButton, MudIcon, PageTitle

### Community 181 - "Change Password Form"
Cohesion: 0.40
Nodes (4): ChangePasswordForm, ConfirmNewPassword, CurrentPassword, NewPassword

### Community 183 - "Search Box Concepts"
Cohesion: 0.67
Nodes (4): TurkishGrammar (Ablative / Dative), RouteNetwork, RouteNetworkCache, SearchBoxTests (web unit)

### Community 184 - "Login Form"
Cohesion: 0.50
Nodes (3): LoginForm, Email, Password

### Community 185 - "Daytime Hero Photo"
Cohesion: 0.50
Nodes (3): hero-day.jpg (daytime hero photo), Aerial Coastal Road Scene, Kaputas Beach Coast (Kas-Kalkan, likely location)

### Community 188 - "Ticket Refund Endpoint"
Cohesion: 1.00
Nodes (3): BusTicketApi, GET api/tickets/{id}/refund-quote, TicketsController (api/tickets)

### Community 190 - "Favicon"
Cohesion: 0.67
Nodes (3): favicon.png (Blazor Web favicon), Default Blazor template logo, Blazor WebAssembly frontend (BusTicket.Web)

## Ambiguous Edges - Review These
- `Aerial Coastal Road Scene` → `Kaputas Beach Coast (Kas-Kalkan, likely location)`  [AMBIGUOUS]
  src/BusTicket.Web/wwwroot/media/hero-day.jpg · relation: conceptually_related_to

## Knowledge Gaps
- **954 isolated node(s):** `HttpContext`, `Principal`, `IsAuthenticated`, `UserId`, `Role` (+949 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 1269 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **30 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `DateOnly` connect `Trip Integration Tests` to `Trip Date Card`, `Trip Date Window`, `Trip Entity Tests`, `Web Client Test Doubles`, `Trip Search Service`, `Text Formatting Unit Tests`, `Web BusTicketApi Client`, `Turkey Time Display`, `Trip Search Query`, `Company Trip Service`, `Trip Dates Endpoint`, `Demo Catalog Seed`, `Weekly Routes and Offers`, `Recurring Trip Schedule`, `Trip Day Picker`, `Audit Log Service`?**
  _High betweenness centrality (0.101) - this node is a cross-community bridge._
- **What connects `HttpContext`, `Principal`, `IsAuthenticated` to the rest of the system?**
  _954 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Auth and Company Test Helpers` be split into smaller, more focused modules?**
  _Cohesion score 0.06115676359039191 - nodes in this community are weakly interconnected._
- **Why does `SessionManager` connect `Session Manager Core` to `Auth and Company Test Helpers`, `JWT Auth State Provider`, `Shared Contract Namespaces`, `Booking Sweeper`, `Turkey Time Display`, `Web Auth API`, `Browser Session Storage`, `Session Manager Tests`, `Auth Handler Tests`, `Auth Message Handler`, `Refresh Token Rotation`?**
  _High betweenness centrality (0.041) - this node is a cross-community bridge._
- **Should `Trip Integration Tests` be split into smaller, more focused modules?**
  _Cohesion score 0.09854423292273236 - nodes in this community are weakly interconnected._
- **Why does `RouteNetworkCache` connect `Web Client Test Doubles` to `Auth and Company Test Helpers`, `Shared Contract Namespaces`, `Web BusTicketApi Client`, `Turkey Time Display`, `EF Core Migrations`, `Refresh Token Rotation`?**
  _High betweenness centrality (0.040) - this node is a cross-community bridge._

### Low-confidence Hints
_AMBIGUOUS edges — the extractor was unsure. Verify before acting on these._

- **What is the exact relationship between `Aerial Coastal Road Scene` and `Kaputas Beach Coast (Kas-Kalkan, likely location)`?**
  _Edge tagged AMBIGUOUS (relation: conceptually_related_to) - confidence is low._