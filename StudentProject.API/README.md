# منصة إدارة طلاب الدروس — Backend

منصة يدير فيها كل مدرس طلابه وفيديوهاته. الفيديوهات على يوتيوب (`unlisted`)، والمنصة وسيط يعرضها للطلاب حسب صفهم الدراسي. الواجهة (React) تُبنى خارجيًا في Google AI Studio اعتمادًا على `openapi.json` في جذر المستودع.

## التقنيات

- Backend: .NET 9، Clean Architecture، CQRS مع MediatR إصدار 12.x، FluentValidation في MediatR pipeline
- Database: PostgreSQL مع EF Core (الافتراضي للتطوير المحلي SQLite — انظر «قاعدة البيانات»)
- Frontend: React عربي RTL مناسب للموبايل (خارج هذا المستودع)
- فيديوهات: YouTube Data API v3 — رفع resumable مباشر من المتصفح إلى قناة كل مدرس، بدون أن يمر الملف بالخادم

## هيكل المشروع

```
StudentProject.Domain          الكيانات والقواعد والواجهات، بدون أي اعتماد خارجي
StudentProject.Application     Commands / Queries / Validators / DTOs / واجهات الخدمات
StudentProject.Infrastructure  EF Core، الجلسات، تشفير كلمات السر، عميل YouTube
StudentProject.API             Controllers رفيعة، Middleware (Auth/CSRF/Envelope)، إعدادات الأمان
tests/
  StudentProject.Domain.Tests
  StudentProject.Application.Tests
  StudentProject.Infrastructure.Tests
  StudentProject.Api.Tests       Integration tests (WebApplicationFactory + fake YouTube)
```

الاعتماديات تتجه للداخل: `API → Application → Domain`، و`Infrastructure` تنفذ واجهات `Application`/`Domain`.

## الأدوار

| الدور | الصلاحيات |
|---|---|
| Admin (واحد فقط) | إنشاء المدرسين، إيقافهم، تغيير كلمة سرهم. لا يدير الطلاب |
| Teacher | إدارة طلابه وفيديوهاته فقط |
| Student | مشاهدة فيديوهات مدرسه الخاصة بصفه فقط |

## قواعد العمل

- المراحل 12 صف ثابتين: ابتدائي 1–6 (`Primary1`…`Primary6`)، إعدادي 1–3 (`Prep1`…`Prep3`)، ثانوي 1–3 (`Secondary1`…`Secondary3`). المدرس يختار منها ولا يضيف صفوف.
- كل طالب له حساب مستقل وتابع لمدرس واحد وصف واحد. اسم المستخدم فريد على مستوى النظام كله (أدمن/مدرسون/طلاب).
- كل فيديو تابع لمدرس وصف.
- لا يوجد تسجيل ذاتي. نسيان كلمة السر: الطالب يكلم المدرس، والمدرس يكلم الأدمن.
- المدرس يقدر: يوقف طالب، ينقله لصف آخر، يرحّل صف كامل، يوقف صف كامل (مع إنهاء جلسات طلابه فورًا).
- الإيقاف هو الافتراضي. الحذف النهائي للطالب عملية منفصلة تتطلب `confirm: true`.
- الطالب (والمدرس والأدمن) له جلسة حية واحدة: أي دخول جديد يلغي الجلسة القديمة من أي جهاز آخر.

## شكل الرد (مهم للواجهة)

> **ملحوظة:** ملفا **Custom Response** و**Response Header** المذكوران في التكليف الأصلي غير موجودين في المستودع. الشكل أدناه هو الافتراض الموثّق والمنفّذ فعليًا، وهو مركّز في `StudentProject.API/Common/ApiResponse.cs` وفي Exception Middleware — يمكن استبداله في مكان واحد عند وصول الملفين.

كل الردود JSON على شكل:

```json
// نجاح
{ "success": true, "message": "OK", "data": { /* ... */ } }

// خطأ
{
  "success": false,
  "message": "البيانات المدخلة غير صحيحة",
  "code": "VALIDATION_ERROR",
  "errors": { "grade": ["صف غير معروف"] }
}
```

أكواد الأخطاء (`code`): `VALIDATION_ERROR` (400)، `UNAUTHORIZED` (401)، `FORBIDDEN` (403)، `CSRF_VALIDATION_FAILED` (403)، `NOT_FOUND` (404)، `USERNAME_TAKEN` / `CONFLICT` (409)، `ACCOUNT_LOCKED` (423)، `RATE_LIMITED` (429)، وأكواد يوتيوب في قسم الفيديوهات.

هيدرز كل رد من `/api`: `X-Request-Id` (يُمرَّر من الطلب إن وُجد)، `X-Api-Version: 1`، و`Cache-Control: no-store`.

قوائم الصفحات داخل `data`:

```json
{ "items": [ /* ... */ ], "pageNumber": 1, "pageSize": 20, "totalCount": 42, "totalPages": 3, "hasPreviousPage": false, "hasNextPage": true }
```

## الأمان

- Session مخزّنة في السيرفر (hash للتوكن في قاعدة البيانات)، والتوكن العشوائي في كوكي `HttpOnly; Secure; SameSite=Lax` (الاسم `sp_session`). عمر الجلسة 7 أيام.
- حماية CSRF: كل طلب يغيّر بيانات (POST/PUT/PATCH/DELETE) لمسار محمي يتطلب هيدر `X-CSRF-TOKEN`. يُستلم التوكن من رد تسجيل الدخول أو `GET /auth/csrf` (الاستدعاء الأخير يُدوّر التوكن). تسجيل الدخول نفسه مستثنى (لا جلسة بعد) لكنه محمي بالـ rate limiting والقفل المؤقت.
- تشفير كلمات السر بـ PBKDF2-HMAC-SHA256 (600,000 iterations افتراضيًا، قابل للضبط) مع salt عشوائي لكل كلمة سر.
- Rate limiting على تسجيل الدخول (100/دقيقة/IP) + قفل مؤقت للحساب بعد 5 محاولات فاشلة لمدة 15 دقيقة.
- إيقاف الحساب أو تغيير كلمة السر يلغي كل جلساته فورًا؛ والتحقق من «الحساب موقوف» يتم في كل طلب.
- كل استعلام للمدرس مفلتر بـ `TeacherId` المأخوذ من الجلسة (claims) وليس من الطلب. استعلامات الطالب مفلترة بـ `TeacherId` و`GradeId` من الجلسة.
- بيانات الأدمن الأولى من متغيرات البيئة فقط، وليست في الكود. لا توجد أي endpoint لإنشاء أدمن ثانٍ.
- refresh tokens الخاصة بيوتيوب ورابط الرفع (upload URL) مشفّرة بـ AES-256-GCM في قاعدة البيانات، ولا تصل للمتصفح ولا تُسجّل في logs أبدًا (رابط الرفع يُرجع مرة واحدة عند الإنشاء، ولصاحبه فقط عند طلب الاستئناف).

## الـ APIs

الأساس: `/api/v1`. كل الطلبات من الواجهة بـ `credentials: "include"`، وأي طلب معدِّل بهيدر `X-CSRF-TOKEN`.

### Auth (الكل)

| Method | Path | Body | ملاحظات |
|---|---|---|---|
| POST | /auth/login | `username`, `password` | يضع كوكي الجلسة ويرجع بيانات المستخدم + CSRF token |
| POST | /auth/logout | — | يتطلب CSRF |
| GET | /auth/me | — | المستخدم الحالي |
| GET | /auth/csrf | — | CSRF token جديد للجلسة |

```http
POST /api/v1/auth/login
Content-Type: application/json

{ "username": "teacher1", "password": "TeacherPass123" }
```
```json
// 200 OK
{ "success": true, "message": "تم تسجيل الدخول بنجاح",
  "data": { "user": { "id": "...", "username": "teacher1", "fullName": "...", "role": "Teacher" },
            "csrfToken": "..." } }
// مع هيدر Set-Cookie: sp_session=...; HttpOnly; Secure; SameSite=Lax; Path=/; Max-Age=604800

// 401 عند خطأ بيانات الدخول
{ "success": false, "message": "اسم المستخدم أو كلمة المرور غير صحيحة", "code": "UNAUTHORIZED" }

// 423 بعد 5 محاولات فاشلة (قفل 15 دقيقة)
{ "success": false, "message": "تم قفل الحساب مؤقتاً... حاول بعد 15 دقيقة", "code": "ACCOUNT_LOCKED" }
```

### Admin — دور Admin فقط

| Method | Path | Body |
|---|---|---|
| GET | /admin/teachers?search=&page=&pageSize= | |
| POST | /admin/teachers | `fullName`, `username`, `password` |
| PATCH | /admin/teachers/{id}/status | `isActive` |
| PUT | /admin/teachers/{id}/password | `newPassword` |

```http
POST /api/v1/admin/teachers
X-CSRF-TOKEN: <token>
{ "fullName": "أحمد محمد", "username": "ahmed", "password": "TeacherPass123" }
```
```json
// 201 Created
{ "success": true, "message": "تم إنشاء حساب المدرس بنجاح",
  "data": { "id": "...", "fullName": "أحمد محمد", "username": "ahmed", "isActive": true, "createdAt": "2026-01-01T10:00:00Z" } }

// 409 إذا كان اسم المستخدم مستخدمًا في أي دور
{ "success": false, "message": "اسم المستخدم مستخدم بالفعل", "code": "USERNAME_TAKEN" }

// إيقاف مدرس: PATCH .../status { "isActive": false }  → تُنهى كل جلساته فورًا
// تغيير كلمة سر: PUT .../password { "newPassword": "..." } → تُنهى كل جلساته
```

### Teacher — دور Teacher فقط

| Method | Path | Body |
|---|---|---|
| GET | /teacher/students?grade=&search=&page=&pageSize= | |
| POST | /teacher/students | `fullName`, `username`, `password`, `grade` |
| PUT | /teacher/students/{id} | `fullName`, `grade` |
| PATCH | /teacher/students/{id}/status | `isActive` |
| PUT | /teacher/students/{id}/password | `newPassword` |
| DELETE | /teacher/students/{id} | `confirm` (يجب `true`) |
| POST | /teacher/grades/{grade}/promote | `targetGrade` |
| POST | /teacher/grades/{grade}/deactivate | `confirm` (يجب `true`) |
| GET | /teacher/grades | الصفوف الـ12 مع عدد طلاب هذا المدرس في كل صف |
| GET | /teacher/videos?grade=&page=&pageSize= | |
| POST | /teacher/videos | `title`, `youtubeUrl`, `grade` (رابط يدوي) |
| PUT | /teacher/videos/{id} | `title`, `youtubeUrl`, `grade` |
| DELETE | /teacher/videos/{id} | حذف من المنصة فقط، لا يحذف من يوتيوب |

```http
POST /api/v1/teacher/students
X-CSRF-TOKEN: <token>
{ "fullName": "سارة علي", "username": "sara1", "password": "StudentPass123", "grade": "Primary1" }
```
```json
// 201 Created
{ "success": true, "message": "تم إنشاء حساب الطالب بنجاح",
  "data": { "id": "...", "fullName": "سارة علي", "username": "sara1", "teacherId": "...",
            "grade": "Primary1", "gradeId": "...", "isActive": true, "createdAt": "..." } }

// 400 لصف غير معروف
{ "success": false, "message": "البيانات المدخلة غير صحيحة", "code": "VALIDATION_ERROR",
  "errors": { "grade": ["صف غير معروف"] } }

// طالب مدرس آخر → 404 (لا يُكشف وجوده)
{ "success": false, "message": "الطالب غير موجود", "code": "NOT_FOUND" }

// ترحيل صف: POST /teacher/grades/Primary1/promote  { "targetGrade": "Primary2" }
// → data: { "movedCount": 12, "fromGrade": "Primary1", "toGrade": "Primary2" }

// إيقاف صف كامل: POST /teacher/grades/Prep1/deactivate  { "confirm": true }
// → data: { "studentsDeactivated": 8, "grade": "Prep1" }  (وتُنهى جلساتهم)
```

```http
POST /api/v1/teacher/videos
{ "title": "درس الجبر ١", "youtubeUrl": "https://youtu.be/abc123XYZ09", "grade": "Secondary1" }
```
```json
// 201 — يُستخرج videoId ويُطبَّع الرابط، ويُرجع embedUrl جاهز للعرض
{ "success": true, "message": "تمت إضافة الفيديو بنجاح",
  "data": { "id": "...", "title": "درس الجبر ١",
            "youtubeUrl": "https://www.youtube.com/watch?v=abc123XYZ09",
            "youtubeVideoId": "abc123XYZ09",
            "embedUrl": "https://www.youtube-nocookie.com/embed/abc123XYZ09",
            "teacherId": "...", "grade": "Secondary1", "gradeId": "...", "isActive": true, "createdAt": "..." } }
```

### Student — دور Student فقط

| Method | Path | ملاحظات |
|---|---|---|
| GET | /student/videos | فيديوهات مدرّسه الخاصة بصفّه فقط |
| GET | /student/videos/{id} | 404 إن لم يكن من صفّه/مدرّسه |

```json
// GET /api/v1/student/videos  →  200
{ "success": true, "message": "OK",
  "data": [ { "id": "...", "title": "...", "youtubeVideoId": "...",
              "embedUrl": "https://www.youtube-nocookie.com/embed/...", "grade": "Primary1", "...": "..." } ] }
```

### Grades

`GET /api/v1/grades` (أي دور مسجل): أسماء الصفوف الـ12.

## فيديوهات يوتيوب: ربط القناة والرفع المباشر

كل مدرس يربط قناة يوتيوب واحدة (ينشئها بنفسه) عبر Google OAuth مرة واحدة. الرفع يتم من المتصفح **مباشرة** إلى Google (resumable upload) — الملف لا يخزَّن ولا يمر على خادمنا. الخصوصية دائمًا `unlisted` ولا يظهر الفيديو للطلاب إلا بعد أن يتحقق الخادم من يوتيوب أنه على قناة هذا المدرس وبخصوصية `unlisted`.

| Method | Path | Body / ملاحظات |
|---|---|---|
| GET | /teacher/youtube/status | `{ connected, channelId, channelTitle, connectedAt }` |
| GET | /teacher/youtube/connect?returnUrl= | يرجع `{ authorizationUrl }` — افتحه في نافذة منبثقة. `state` عشوائي مربوط بجلسة المدرس (صالح 10 دقائق واستخدام واحد). `returnUrl` اختياري ويجب أن يكون على origin من `AllowedOrigins` |
| GET | /teacher/youtube/callback?code=&state= | رابط إعادة توجيه Google (يُسجَّل في Google Cloud). يتحقق من `state`، يحفظ refresh token مشفّرًا + اسم القناة، ثم يعيد التوجيه إلى `returnUrl?youtube=connected` إن وُجد أو يرجع JSON |
| DELETE | /teacher/youtube/disconnect | يحذف الربط محليًا ويحاول إلغاء التوكن عند Google (best-effort) |
| POST | /teacher/youtube/uploads/initiate | `{ title, grade, contentType, fileSizeBytes, madeForKids }` → `201 { uploadId, uploadUrl, expiresAt }` |
| POST | /teacher/youtube/uploads/complete | `{ uploadId, youtubeVideoId }` → يتحقق ثم ينشئ الفيديو |
| GET | /teacher/youtube/uploads | قائمة محاولات الرفع لهذا المدرس (بدون روابط) |
| GET | /teacher/youtube/uploads/{id}/resume-url | رابط استكمال الرفع لصاحبه فقط إن كان نشطًا |

```http
GET /api/v1/teacher/youtube/connect?returnUrl=https://app.example.com/teacher/videos
```
```json
// 200
{ "success": true, "message": "OK",
  "data": { "authorizationUrl": "https://accounts.google.com/o/oauth2/v2/auth?client_id=...&scope=https%3A%2F%2Fwww.googleapis.com%2Fauth%2Fyoutube.upload+https%3A%2F%2Fwww.googleapis.com%2Fauth%2Fyoutube.readonly&state=...&access_type=offline&prompt=consent&..." } }
```

النطاقات (scopes) المطلوبة هي الأقل كفاية: `youtube.upload` للرفع على قناة المدرس، و`youtube.readonly` لقراءة القناة والتحقق من الفيديو. لا نطلب `youtube` الكامل.

```http
POST /api/v1/teacher/youtube/uploads/initiate
Origin: https://app.example.com
X-CSRF-TOKEN: <token>
{ "title": "درس الكسور", "grade": "Primary3", "contentType": "video/mp4", "fileSizeBytes": 52428800, "madeForKids": false }
```
```json
// 201 — uploadUrl capability URL: سلمه للمتصفح ليرفع مباشرة إلى Google، ولا تسجّله في logs
{ "success": true, "message": "تم إنشاء جلسة الرفع...",
  "data": { "uploadId": "...", "uploadUrl": "https://www.googleapis.com/upload/youtube/v3/videos?...&upload_id=...", "expiresAt": "..." } }

// 409 إن لم تربط القناة بعد
{ "success": false, "message": "لم يتم ربط قناة يوتيوب بعد. اربط قناتك أولاً من صفحة الفيديوهات", "code": "YOUTUBE_NOT_CONNECTED" }

// 409 إذا سُحب الربط أو انتهى التوكن
{ "success": false, "message": "انتهى ربط يوتيوب أو تم سحبه. أعد ربط القناة من فضلك", "code": "YOUTUBE_REAUTH_REQUIRED" }

// 429 عند استنفاد الحصة اليومية للمشروع كله (100 رفع/يوم افتراضيًا)
{ "success": false, "message": "تم الوصول إلى الحد اليومي لرفع الفيديوهات (100 رفع يومياً). حاول غداً", "code": "QUOTA_EXCEEDED" }
```

**تسلسل الرفع في المتصفح (للتنفيذ في الواجهة):**

1. استدعِ `initiate` واحتفظ بـ `uploadId` و`uploadUrl` (في الذاكرة، ويمكن حفظ `uploadId` فقط ثم طلب `resume-url` عند الاستئناف).
2. ارفع الملف على أجزاء (chunks، مثلًا 8MB) بطلبات `PUT` على `uploadUrl` مع هيدر `Content-Range: bytes <start>-<end>/<total>` — راجع توثيق Resumable Uploads الرسمي. تقدم الرفع = البايتات المرسلة / `fileSizeBytes`.
3. عند الانقطاع: استأنف من آخر بايت مؤكد — أرسل `PUT` بحجم صفر و`Content-Range: bytes */<total>` لقراءة هيدر `Range` من رد `308`، ثم أكمل من هناك. (الـ `uploadUrl` صالح لمدة أسبوع تقريبًا، ونخزّنه مشفّرًا 7 أيام.)
4. عند اكتمال الرفع يرد Google ببيانات الفيديو (`id`). استدعِ `complete` بـ `{ uploadId, youtubeVideoId }`: يتحقق الخادم أن الفيديو على قناة المدرس وبخصوصية `unlisted`، ثم يظهر للطلاب. أخطاء محتملة: `VIDEO_NOT_FOUND_ON_YOUTUBE` (المعالجة لم تنتهِ — أعد المحاولة بعد قليل)، `VIDEO_NOT_UNLISTED`، `FORBIDDEN` إن كان الفيديو على قناة أخرى.

> حذف فيديو من المنصة لا يحذف الفيديو من يوتيوب.

### إعداد Google Cloud (مرة واحدة)

1. أنشئ مشروعًا في [Google Cloud Console](https://console.cloud.google.com/) وفعّل **YouTube Data API v3** من المكتبة.
2. من **APIs & Services → OAuth consent screen**: اختر النوع المناسب، أضف نطاقات `youtube.upload` و`youtube.readonly`، وأضف حسابات المدرسين كـ **Test users** ما دمت في وضع Testing.
3. من **Credentials → Create OAuth client ID (Web application)**: أضف Authorized redirect URI مساويًا تمامًا لـ `YouTube:RedirectUri` (مثل `https://app.example.com/api/v1/teacher/youtube/callback`)، وانسخ Client ID/Secret إلى متغيرات البيئة.
4. الحصة الافتراضية: **100 رفع/يوم للمشروع كله** (و10,000 وحدة قراءة/يوم). عند النمو اطلب زيادة الحصة من صفحة Quotas، وستحتاج مراجعة OAuth verification من Google قبل تجاوز حد الـ Test users أو استخدام النطاقات الحساسة في الإنتاج — راجع وثائق Google الحالية للتحقق ومتطلبات المراجعة.
5. أنشئ مفتاح تشفير التوكنز (32 بايت base64) مرة واحدة واحفظه كسرّ بيئة: `python3 -c "import os,base64;print(base64.b64encode(os.urandom(32)).decode())"`.

## التشغيل

المتطلبات: .NET SDK 9.0.x. قاعدة البيانات: SQLite ملف محلي افتراضيًا، أو PostgreSQL بضبط سلسلة الاتصال (تحتوي `Host=`).

```bash
# إعداد أول أدمن (مرة واحدة فقط — بلا أسرار في الكود)
export Admin__Username="rootadmin"
export Admin__Password="AdminPass123"      # غيّرها لقيمة قوية
export Admin__FullName="Administrator"

# (اختياري) يوتيوب
export YouTube__ClientId="..."
export YouTube__ClientSecret="..."
export YouTube__RedirectUri="http://localhost:5049/api/v1/teacher/youtube/callback"
export YouTube__TokenEncryptionKey="<base64-32-bytes>"

dotnet restore
dotnet run --project StudentProject.API --launch-profile http   # http://localhost:5049
```

عند بدء التشغيل يُنشأ المخطط (`EnsureCreated`) وتُبذر الصفوف الـ12، ويُنشأ الأدمن إن لم يوجد. **قبل الإنتاج على PostgreSQL** يُفضّل توليد Migrations (`dotnet ef migrations add Initial --project StudentProject.Infrastructure --startup-project StudentProject.API`) والتحول إليها.

متغيرات البيئة الأساسية:

| المتغير | الافتراضي | الوصف |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | `Data Source=studentdb.db` | SQLite أو PostgreSQL (`Host=...`) |
| `Admin__Username` / `Admin__Password` / `Admin__FullName` | — | بذرة الأدمن الوحيد (تُستخدم مرة واحدة عند غياب أي أدمن) |
| `Security__CookieSecure` | `true` | اجعلها `false` فقط في تطوير http المحلي |
| `Security__AllowedOrigins__0..n` | localhost:5173/3000 | أصول الواجهة المسموحة (CORS + روابط إعادة يوتيوب) |
| `Security__PasswordHashIterations` | `600000` | قلّلها فقط في التطوير/التيستات |
| `YouTube__ClientId` / `YouTube__ClientSecret` / `YouTube__RedirectUri` | فارغ = معطّل | إعدادات Google Cloud |
| `YouTube__TokenEncryptionKey` | — | إلزامي عند تفعيل يوتيوب (32 بايت base64) |
| `YouTube__DailyUploadQuota` | `100` | حد رفع المشروع اليومي |

## التيستات

```bash
dotnet test StudentProject.sln
```

تشمل تيستات تثبت: مدرس لا يصل لبيانات مدرس آخر، طالب لا يرى صفًا آخر، الحساب الموقوف يُطرد فورًا، الدخول من جهاز ثانٍ يلغي الأول، طلب بدون CSRF يُرفض، لا يمكن إنشاء أدمن ثانٍ، وقفل الحساب بعد المحاولات الفاشلة، وتدفق يوتيوب كاملًا بعميل وهمي (ربط، رفع، تحقق، حصة يومية).

CI: `.github/workflows/ci.yml` يبني ويشغّل التيستات وينتج `openapi.json` كأرتيفاكت عند كل push.

## ملاحظات للواجهة (Google AI Studio)

- ملف `openapi.json` (جذر المستودع) هو المرجع الدقيق للأنواع والحقول.
- كل الطلبات بـ `credentials: "include"`، ولا يُخزن أي توكن في localStorage: كوكي الجلسة HttpOnly، وتوكن CSRF يُحتفظ به في الذاكرة فقط.
- أثناء التصميم في AI Studio استخدم mock data بنفس شكل الرد أعلاه.
- في النشر: الواجهة والـ API على نفس الدومين حتى تعمل الكوكيز، مع HTTPS (و`SameSite=Lax` يسمح بعودة Google من الـ callback بالكوكي).
- يوتيوب يعرض بـ embed (`embedUrl` من الـ API، نستخدم `youtube-nocookie.com`)، والفيديو `unlisted`: من يملك الرابط يستطيع المشاهدة — هذا لا يمنع تسريب اللينك تمامًا.
- شاشتا الربط والرفع تُبنيان من endpoints قسم يوتيوب أعلاه (`openapi.json` محدّث).

## التشغيل

انظر «التشغيل» أعلاه: المتطلبات، متغيرات البيئة، وبدء التشغيل والتيستات.
