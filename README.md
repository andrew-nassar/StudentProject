# StudentProject — منصة إدارة طلاب الدروس (Backend)

 .NET 9 Backend بـ Clean Architecture و MediatR 12: جلسات آمنة بالكوكي، أدمن واحد، مدرسون يديرون طلابهم في الصفوف الـ12 الثابتة، وطلاب يشاهدون فيديوهات يوتيوب (`unlisted`) الخاصة بمدرسهم وصفهم. رفع الفيديوهات يتم مباشرة من المتصفح إلى قناة كل مدرس على يوتيوب (resumable upload) بعد ربطها مرة واحدة عبر Google OAuth.

التوثيق الكامل (الـ endpoints بأمثلة JSON، التشغيل، متغيرات البيئة، إعداد Google Cloud) في [StudentProject.API/README.md](StudentProject.API/README.md)، و`openapi.json` في جذر المستودع هو مرجع الواجهة.

```bash
dotnet test StudentProject.sln
dotnet run --project StudentProject.API
```
