# Zayed Laser Studio — المرحلة 1 (SolidWorks 2024 SP5.0)

## التشغيل في 4 خطوات (Visual Studio 2026)

1. فك ضغط `ZayedLaserStudio_Phase1.zip` في مكان ثابت على الجهاز (مثل `C:\Dev\ZayedLaserStudio`).
2. افتح **`ZayedLaserStudio.sln`** في **Visual Studio 2026**.
   * تأكد إن عندك Workload: **`.NET desktop development`** + **`.NET Framework 4.8 targeting pack`** من Visual Studio Installer.
   * تأكد إن مسار مكتبات SolidWorks موجود في:
     `C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\api\redist\`
3. اختار أعلى الشاشة **`Release`** و **`x64`** ثم اعمل **`Build > Build Solution`** (`Ctrl+Shift+B`).
4. كليك يمين على **`register.bat`** → **`Run as administrator`**، وبعدها افتح **SolidWorks 2024 SP5.0**.

## النتيجة المتوقعة
* هيظهر تبويب جديد في شريط الأدوات باسم **`Zayed Laser`** فيه الـ 8 أزرار بأيقونات واضحة.
* هتظهر أيقونة **`Zayed Laser Studio`** في الـ **Task Pane** على اليمين تعرض حالة الملف المفتوح والأزرار السريعة.
* زر **`Settings`** شغال بالكامل ويحفظ الإعدادات في `%AppData%\ZayedLaserStudio\settings.json` وينشئ فولدرات `C:\Zayed_Studio\` تلقائيًا.

> **لو الـ Build قال إن مسار Interop مختلف:** افتح `src\ZayedLaserStudio\ZayedLaserStudio.csproj` وعدّل سطر `<SolidWorksRedistPath>` لمسار `api\redist` الفعلي على جهازك.
