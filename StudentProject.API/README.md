# منصة إدارة طلاب الدروس

منصة يدير فيها كل مدرس طلابه وفيديوهاته. الفيديوهات على يوتيوب (Unlisted)، والمنصة وسيط يعرضها للطلاب حسب صفهم الدراسي.

## التقنيات
- Backend: ‎.NET 10، Clean Architecture، CQRS مع MediatR إصدار 12.x
- Database: PostgreSQL مع EF Core
- Frontend: React (يتبني في Google AI Studio)، عربي RTL ومناسب للموبايل

## هيكل المشروع
```
src/
  Project.Domain          الكيانات والقواعد، بدون أي اعتماد خارجي
  Project.Application     Commands / Queries / Validators / Interfaces
  Project.Infrastructure  EF Core، الجلسات، تشفير الباسورد
  Project.Api             Controllers، Middleware، إعدادات الأمان
tests/
  Project.Domain.Tests
  Project.Application.Tests
  Project.Infrastructure.Tests
  Project.Api.Tests       Integration tests
```

## الأدوار
| الدور | الصلاحيات |
|---|---|
| Admin (واحد فقط) | إنشاء المدرسين، إيقافهم، تغيير كلمة سرهم. لا يدير الطلاب |
| Teacher | إدارة طلابه وفيديوهاته فقط |
| Student | مشاهدة فيديوهات مدرسه الخاصة بصفه |

## قواعد العمل
- المراحل 12 صف ثابتين: ابتدائي 1–6، إعدادي 1–3، ثانوي 1–3. المدرس يختار منها ولا يضيف صفوف.
- كل طالب له حساب مستقل، وتابع لمدرس واحد وصف واحد. اسم المستخدم فريد على مستوى النظام.
- كل فيديو تابع لمدرس وصف.
- لا يوجد تسجيل ذاتي. نسيان كلمة السر: الطالب يكلم المدرس، والمدرس يكلم الأدمن.
- المدرس يقدر: يوقف طالب، ينقله لصف آخر، يرحّل صف كامل، يوقف صف كامل.
- الإيقاف هو الافتراضي. المسح النهائي عملية منفصلة بتأكيد.
- الطالب يفتح من جهاز واحد: أي دخول جديد يلغي الجلسة القديمة.

## الأمان
- Session مخزنة في السيرفر، والتوكن العشوائي في كوكي `HttpOnly; Secure; SameSite=Lax`.
- حماية CSRF في كل طلب يغيّر بيانات (هيدر `X-CSRF-TOKEN`).
- تشفير الباسورد بـ ASP.NET Core `PasswordHasher`.
- Rate limiting وقفل مؤقت على تسجيل الدخول.
- إيقاف الحساب أو تغيير الباسورد يلغي كل جلساته فورًا.
- كل استعلام للمدرس مفلتر بـ `TeacherId` من الجلسة، وليس من الطلب.
- بيانات الأدمن الأولى من environment variables، وليست في الكود.

## الـ APIs
الأساس: `/api/v1`

### Auth (الكل)
| Method | Path | Body |
|---|---|---|
| POST | /auth/login | username, password |
| POST | /auth/logout | |
| GET | /auth/me | |
| GET | /auth/csrf | |

### Admin
| Method | Path | Body |
|---|---|---|
| GET | /admin/teachers | |
| POST | /admin/teachers | fullName, username, password |
| PATCH | /admin/teachers/{id}/status | isActive |
| PUT | /admin/teachers/{id}/password | newPassword |

### Teacher
| Method | Path | Body |
|---|---|---|
| GET | /teacher/students?grade=&search=&page=&pageSize= | |
| POST | /teacher/students | fullName, username, password, grade |
| PUT | /teacher/students/{id} | fullName, grade |
| PATCH | /teacher/students/{id}/status | isActive |
| PUT | /teacher/students/{id}/password | newPassword |
| DELETE | /teacher/students/{id} | confirm |
| POST | /teacher/grades/{grade}/promote | targetGrade |
| POST | /teacher/grades/{grade}/deactivate | confirm |
| GET | /teacher/videos?grade= | |
| POST | /teacher/videos | title, youtubeUrl, grade |
| PUT | /teacher/videos/{id} | title, youtubeUrl, grade |
| DELETE | /teacher/videos/{id} | |

### Student
| Method | Path |
|---|---|
| GET | /student/videos |
| GET | /student/videos/{id} |

### قيم `grade`
`Primary1`…`Primary6`، `Prep1`…`Prep3`، `Secondary1`…`Secondary3`

## شكل الرد
يحدده ملفا **Custom Response** و**Response Header** الموجودان في فولدر المشروع. يجب على الإيجنت توثيق شكل الرد الفعلي هنا بأمثلة JSON للنجاح والخطأ بعد قراءتهما.

## ملاحظات للواجهة (Google AI Studio)
- ملف `openapi.json` هو المرجع الدقيق للأنواع والحقول.
- كل الطلبات بـ `credentials: "include"`، ولا يُخزن أي توكن في localStorage.
- أثناء التصميم في AI Studio استخدم mock data بنفس شكل الرد.
- في النشر: الواجهة والـ API على نفس الدومين، حتى تعمل الكوكيز.
- يوتيوب يعرض بـ embed، والفيديو يكون Unlisted. هذا لا يمنع تسريب اللينك تمامًا.

## التشغيل
يكمله الإيجنت: المتطلبات، متغيرات البيئة، الـ migrations، وأوامر التشغيل والتيست.
