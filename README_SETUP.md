# Zayed Laser Studio — v2 (SolidWorks 2024 SP5.0)

إضافة SolidWorks لتصميم وصلات الليزر (Living Hinge). الريبو ده نسخة مطوّرة من `khaledzayeds/ZayedLaserStudio` — **بدون أي push على ريبو لودا**، التسليم zip و/أو فرع على حسابنا.

**حالة النسخة الحالية:** الخطوة 1 (الأساس) ✅ + الخطوة 2 (الأنماط) ✅ + الخطوة 3 (Flat/Bent) ✅ + الخطوة 4 (DXF) ✅.

---

## 1) اللي اتغيّر في الخطوة دي (تثبيت الـ5 عيوب)

### (١) `Core/SettingsService.cs` — كتابة JSON من غير BOM ومن غير كتابة أثناء القراءة
- **قبل:** `File.WriteAllText(path, Encoding.UTF8.GetString(ms.ToArray()), Encoding.UTF8)` — النص اللي راجع من الـserializer بيتحوّل لـstring وبعدين يترمّز تاني بـ`Encoding.UTF8` (اللي بتحط BOM)، فالملف كان بيطلع عليه **BOM مرتين**، والتحميل اللي بعده ممكن يفشل.
- **بعد:** الكتابة بـ`new UTF8Encoding(false)` (من غير BOM خالص)، ولو الـserializer حطّ `\uFEFF` في أول النص بيتشال.
- **قبل:** `Load()` كان بينده `Save(defaults)` من جوه مسار القراءة، أي بيكتب فوق الملف اللي هو بيقرأه.
- **بعد:** الملف بيتقرأ بالكامل ويتقفل الأول (`FileStream` + `MemoryStream`)، وبعدها بس يحصل أي كتابة. لو الملف مش موجود يتعمل مرة واحدة. لو الملف تالف بيتنقل لجانب باسم `settings.json.corrupt-<timestamp>` بدل ما يتمسح في صمت.
- الكتابة بقت عبر temp + `File.Replace` (fallback: `File.Copy`)، فانقطاع الكهربا وسط الحفظ مش هيقطع الملف.
- `DataContractJsonSerializer` بقى بيتعمل لكل نداء بدل instance ثابت مش آمن مع أكثر من thread.
- `StudioSettings.Normalize()` جديد: بيصلّح `null` (زي `Profiles`) والقيم الصفر/السالب اللي جاية من JSON بدل ما توصل لسوليد وركس كأبعاد غلط.

### (٢) `Addin.cs` — حماية من الانهيار
- `ConnectToSW` كله جوه `try/catch`: أي استثناء بيطلع رسالة + سطر في اللوج ويرجّع `false`، ومش بيسيب الإضافة نص-مبنية (فيه `TryCleanupAfterFailedConnect`).
- `try/catch` على `OnActiveDocChange` و `OnFileNewNotify` (بينفذوا على thread سوليد وركس وقت فتح الملفات) وعلى `OnSettings` وعلى كل أزرار الشريط عبر `SafeRun`.
- null checks على `CreateTaskpaneView2` (لو رجّع null الشريط بيكمل شغال والـTask Pane بيتخطى) وعلى `GetTitle()` (ممكن ترجّع null).
- `Dispatcher.BeginInvoke` بدل `Invoke` في تحديث الـTask Pane: `Invoke` بيعمل block لـthread الإشعارات بتاع سوليد وركس، وده الطريق الكلاسيكي لـdeadlock وقت فتح/قفل الملفات.
- لوج بسيط في `%AppData%\ZayedLaserStudio\addin.log` عشان أي عطل يبقى له أثر.

### (٣) `ZayedLaserStudio.csproj` — Copy Local = False
كل مراجع الـinterop التلاتة (`sldworks`, `swconst`, `swpublished`) بقت `<Private>false</Private>`. سوليد وركس مسجّل الـinterop بتاعته في الـGAC؛ نسخة تانية جنب الـDLL بتخلي سوليد وركس يحمّل نسخة قديمة/مختلفة — وده سبب مشكلة "الإضافة اختفت بعد التحديث".

### (٤) مرجع `SolidWorks.Interop.swcommands` اتشال
مش مستخدم في أي ملف، وكان بيتنسخ مع الـoutput من غير داعي.

### (٥) `RemoveCommandGroup2(MainCmdGroupId, true)` بدل `RemoveCommandGroup`
`RemoveCommandGroup` القديم كان بيسيب بيانات الجروب في الـregistry، فكل reload كان بيسيب أثر وراه. الجديد بينضّف الـregistry كمان (وكذلك في مسار التنظيف بعد فشل التحميل).

---

## 2) مولّد أنماط الهينج (الخطوة 2)

مشروع جديد `src/ZayedLaser.Geometry` — مكتبة C# خالصة (netstandard2.0) ملهاش أي علاقة بسوليد وركس، عشان تقدر تتختبر وتترسم من غير ما تفتح البرنامج.

### النمط = صف في جدول بيانات
`HingePatterns.cs` فيه `HingePattern` (اسم + `Kappa` + دالة توليد إحداثيات) و`HingePatternTable` اللي فيه الصفوف. **إضافة نمط جديد = صف جديد + كلاس صغير**، ومفيش أي حاجة تانية في الإضافة بتتغير (الـUI بيقرأ الجدول من `Core/HingePatternCatalog.cs`).

الأنماط الحالية: `straight` (شبكة مستقيمة)، `serpentine` (متموج)، `morse` (شرطة ونقطة)، `hex` (سداسي متشابك).

### الـpitch بيتحسب من نصف القطر (مع الكيرف)
الموديل في `StrainModel.cs`:

```
strain = Kappa × TwistConstant × (T / 3mm) × (pitchWood / R)
pitchWood = 0.85 × 0.012 × R × 3 / (T × Kappa × 0.041)
pitchTotal = pitchWood + Kerf        ← ده تعويض الكيرف
```

- الوصلة بين كل قصتين بتلف بمقدار `pitch / R` راديان، والخشب بيستحمل الشد ده كـtwist، وحد خشب الأبلكاش حوالي **1.2% shear** قبل ما القشرة تتقطع.
- `Kappa` = معامل النمط: 1.00 مستقيم، 0.90 سداسي، 0.55 متموج (كل ما يقل كل ما يبقى أنعم)، 1.15 مورس (الأثبت).
- بنصمّم على **85% من الحد** مش 100%، لأن الأبلكاش بيتفاوت من لوح للتاني.
- الـpitch بيتحدد بين 0.5 مم و4.5 مم: أقل من كده الشقوق هتلمس بعضها، وأكتر من كده النمط بيبقى فتحات مش هينج.

**أرقام فعلية من الكود** (مم):

| النمط | T=3mm / R=8mm | T=6mm / R=8mm |
|---|---|---|
| straight | 2.14 | 1.15 |
| serpentine | 3.77 | 1.96 |
| morse | 1.88 | 1.02 |
| hex | 2.36 | 1.26 |

### الجسور والحرف
- **الجسر الداخلي = 0.7T** بين أي قصتين جوّه المساحة.
- **الجسر عند الحرف = 0.9T** (العمود اللي مش خارج من الحرف بيقف 0.9T قبل الحد).
- **الأعمدة المتبادلة بتخرج من الحرف نفسه**: كل عمود زوجي قصاته بتعدّي حدود اللوحة فوق وتحت، فمفيش شريط خشب صلب على الحرف يتحنى لوحده ويتكسر — ودي أكتر حاجة بتكسّر بوكسات الهينج في السوق.
- تعويض الكيرف مطبّق على نهاية كل شق: الشعاع بيحرق نص كيرف بعد نهاية المسار، فالمسار بيتقصّر نص كيرف من كل ناحية عشان الخشب الباقي يطلع 0.7T بالظبط مش 0.7T ناقص كيرف.

### فحص قبل القص
`HingeFieldGenerator.Validate` بيرجّع تحذيرات بالعربي لو: الشد فوق الحد، المسافة ضاقت لأقل من الكيرف، الجسر الداخلي أصغر من الكيرف، أو مفيش أي مسار اتولّد.

### إزاي اتأكدت
`devcheck/PatternChecks` (بيتشغل بـ`dotnet run`، ٣٢ فحص) بيرسم الأنماط ويتحقق رقميًا من: الـpitch مطابق للمعادلة، الجسر الداخلي 0.7T بالظبط ومش بيروح (no drift)، الأعمدة المتبادلة بتخرج من الحرف، مفيش قص بره اللوحة، مفيش قص واحد بيمشي من حرف لحرف (اللي هيقطع اللوحة نصين)، ومنحنى الشد بيزيد مع نصف القطر وبيفضل جوّه الحد.

---

## 3) Flat و Bent حقيقيين (الخطوة 3)

المشكلة القديمة: `FeatureCutThin2` كان بيتنفذ على الـconfiguration النشط بس، فالـ**Bent** كان بيطلع جسم مصمت من غير قص، وكل مرة كان لازم يتعمل يدوي.

### الحل: خطة تنفيذ مفصولة عن الـAPI
- `Core/Hosting/IHingeHost.cs` — واجهة صغيرة للعمليات اللي محتاجة سوليد وركس (تأكد configuration، نشّطها، ارسم اسكتش، اعمل Thin Cut، اتأكد إن القص موجود).
- `FlatBentPlanner` في نفس الملف — الترتيب والحالات كلها هنا: **أنشئ Flat → قص Flat → أنشئ Bent → قص Bent**، وكل configuration بياخد اسكتشه واسم القص بتاعه (`ZL_Hinge_<pattern>_Flat` / `ZL_Cut_<pattern>_Flat`).
- `Core/Hosting/SwHingeHost.cs` — الكود الوحيد اللي بيلمس سوليد وركس: كل نداء جوه try/catch وبيرجّع سبب فشل واضح بدل استثناء COM.
- **خطوة تحقق**: بعد كل قص الأداة بترجع للـconfiguration وتتأكد إن الـfeature موجود ومش suppressed. لو سوليد وركس أنشأه وضيّعه، هتقولك بدل ما تسيبك تكتشف بنفسك على الليزر.

### لو Bent فشل، Flat مش بيضيع
الـplanner بيكمّل: Flat بيتقص، وBent بيرجّع رسالة بتسمّي الـconfiguration اللي فشلت والخطوة اللي فشلت (اسكتش / قص / تحقق).

### flexible-ready
- بعد القص بيتكتبوا في الملف كـglobal variables: `ZL_BendAngle` و `ZL_BendRadius` و `Kerf` — عشان أي Flex feature أو Motion Study يقدر يتحكم فيهم من معادلة بدل ما الأرقام تفضل في ديلوج.
- الـconfigs الاتنين فيهم نفس القص، فمقارنة Flat/Bent بتبان في الشجرة على طول.
- **الحركة الحقيقية في الـAssembly/Motion Study محتاجة واحدة من طريقتين** (مش الاتنين من عندي):
  1. **Flex feature** في الـBent مدفوعة بـ`ZL_BendAngle` — أسهل وأسرع، وبتشتغل على لوح مثقوب.
  2. **Split Bodies + Save Bodies** (كل ضلع لوحده part) وبعدها **Hinge mate** (concentric + coincident على محور الهينج) في الـAssembly، وAngle mate مدفوع بـMotion Study. دي الطريقة اللي بتدي حركة صح ١٠٠٪ وبتشوف الكسر في المحاكاة.
- الأداة دلوقتي بتجهّز (1) و(2) من ناحية الأرقام والـconfigs، ومش بتصنع محرك محاكاة من الصفر — ده كان طلبك.

### ملاحظة أمانة
الترتيب والتحقق والـfailure handling **متختبرين فعليًا** بـ`devcheck/FlatBentChecks` (16 فحص بـhost مزيّف، من غير سوليد وركس). الـadapter نفسه (`SwHingeHost`) مش compiled هنا — شوف قسم 5.

---

## 4) تصدير DXF (الخطوة 4)

### الطبقات
| الطبقة | إيه اللي فيها | اللون |
|---|---|---|
| `CUT` | حدود اللوحة + كل شقوق الهينج | أحمر (1) |
| `SCORE` | خطوط الثني — **خط مركزي واحد** لكل ثنية | أصفر (2) |
| `ENGRAVE` | حفر سطحي | أخضر (3) |
| `GUIDE` | إطار الورقة (مش بيتقص) | سماوي (4) |

### المليمتر ومقاس الورقة
- `$INSUNITS = 4` و `$MEASUREMENT = 1` في الـHEADER — ده اللي بيمنع CorelDRAW/LaserCAD إنه يفتح الملف بمقاس بوصة.
- `$LIMMIN/$LIMMAX/$EXTMAX` بيتكتبوا بمقاس الورقة الحقيقي، والرسم بيتوسّط على الورقة.
- الورقة بتتختار تلقائيًا: أصغر مقاس قياسي (A4 → A3 → A2 → A1 → A0) يشيل الرسم + هامش ١٠ مم. لو مفيش مقاس قياسي يكفي، الورقة بتكبر للرسم.
- الملف R12 ASCII بخطوط CRLF ومن غير BOM — أوسع صيغة بتفتح في RDWorks وLaserCAD وLightBurn وCorelDRAW.

### الشق خط مركزي
مسار الليزر بيترسم على **خط المركز**، والكيرف بيبقى على الماكينة. عشان كده:
- كل شق في `CUT` هو خط واحد، مفيش خطين متوازيين بيعملوا فتحة.
- الجسور محسوبة بعد الكيرف (0.7T خشب فعلي)، فالمسار نفسه مقصّر نص كيرف من كل نهاية.
- أي `SCORE` بيتكتب خط واحد. لو حد سلّم شكل مقفول، بيتكتب خطه المركزي مش محيطه — خطين متوازيين كانوا هيتقروا كقص.

### إزاي تستخدمه في سوليد وركس
1. اعمل اسكتش فيه حدود اللوحة وحدده.
2. (اختياري) اعمل اسكتش اسمه `ZL_SCORE` فيه خطوط الثني، واسكتش `ZL_ENGRAVE` للحفر.
3. اضغط **Export DXF** من التاب أو الـTask Pane.
4. الملف بيتحفظ في `C:\Zayed_Studio\04_Projects` باسم زي `panel_straight_T3mm_R8mm_20261225.dxf`.

### إزاي اتأكدت
`devcheck/DxfChecks` — ٢٤ فحص: الـHEADER والوحدات، الطبقات الأربعة، عدد الـentities في كل طبقة، الورقة والمقاس والتمركز، مفيش BOM، CRLF، والـSCORE خط واحد بنفس الـY في الطرفين. وكمان الملف اللي اتولّد (`/downloads/dxf-export-preview.png`) اتقرأ بـparser مستقل ورُسم بالعين: الإطار + اللوحة + الشقوق + خط الثني + الحفر في مكانهم.

### حاجات مش متأكد منها
- `ISketchArc.GetRotationDirection()` — بتحدد اتجاه القوس؛ لو مش موجودة في نسبتك، الأقواس بتتقرأ في اتجاه counter-clockwise الافتراضي (سطر واحد في `SketchReader.cs`).
- القوس بيتكتب في الـDXF كـ`ARC` حقيقي (مش مضلّع)، فلو الماكينة بتحب الـpolylines قولّي وأعملها خيار.
- `Microsoft.Win32.SaveFileDialog` — WPF القياسي، مش محتاج تأكيد.

---

## 5) إزاي تبني

1. فك الضغط في مكان ثابت، مثال `C:\Dev\ZayedLaserStudio`.
2. افتح `ZayedLaserStudio.sln` في **Visual Studio 2022/2026**.
   - Workloads المطلوبة: **`.NET desktop development`** + **`.NET Framework 4.8 targeting pack`**.
3. تأكد إن مسار الـinterop موجود:
   `C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\api\redist\`
   (لو مختلف، عدّل `<SolidWorksRedistPath>` في `src\ZayedLaserStudio\ZayedLaserStudio.csproj`).
4. اختار **`Release`** و **`x64`** ← `Build > Build Solution` (`Ctrl+Shift+B`).

من سطر الأوامر (Developer Command Prompt):

```
msbuild src\ZayedLaserStudio\ZayedLaserStudio.csproj /p:Configuration=Release /p:Platform=x64
```

## 6) تشغيل بدوسة واحدة — `update-and-open.bat`

دبل كليك على `update-and-open.bat` في جذر الريبو. بيعمل بالترتيب:

1. **يوصل لآخر نسخة** — بطريقتين حسب اللي عندك:
   - **عندك clone بـgit** (فيه `.git`): `git fetch origin` ويقارن الـHEAD بـ`origin/v2/foundation-patterns-flatbent-dxf`. لو فيه جديد يعمل `git pull --ff-only`، ولو هو على آخر كوميت يطبع «مفيش تحديث» وينطّ للبيلد. ولو إنت على فرع تاني بيحوّل للفرع الصح لوحده.
   - **عندك فولدر متحمّل من GitHub** (الـzip، ومفيهوش `.git` — دي الحالة اللي كانت بتطلع `fatal: not a git repository`): مابيعتبرهاش خطأ. بينزّل الفرع كـzip من `codeload.github.com`، بيفكها بـ`Expand-Archive -Force` في فولدر مؤقت، وبينسخ محتواها فوق فولدر المشروع — **من غير ما يمسح `update.log` ومن غير ما يستبدل السكربت نفسه وهو شغال**، وبعدها بيكمّل بيلد وتسجيل وفتح. ونفس المسار ده بيشتغل تلقائيًا لو `git` مش متثبّت على الجهاز أصلاً.
2. **يبني** Release|x64 بـMSBuild من Visual Studio 2022 — بيدوّر عليه بـ`vswhere` الأول، وبعدها في مسارات Community / Professional / Enterprise / BuildTools (Program Files و Program Files (x86)).
3. **يسجّل** بـ`RegAsm /codebase` من `Framework64` (v4.0.30319).
4. **يفتح سوليد وركس** من `C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\SLDWORKS.exe`، ولو مش موجود بيقولك تفتحه بنفسك.

**الأدمن:** السكربت بيرفع نفسه تلقائيًا (`Start-Process -Verb RunAs`) مرة واحدة في الأول، لأن التسجيل محتاج أدمن. لو رفضت الـUAC بيوقف ويقولك.

**لو البيلد فشل:** بيوقف على طول — **مش بيسجّل ومش بيفتح سوليد وركس**، والأخطاء بتطبع في النافذة وتتكتب في `update.log` جنب السكربت. النسخة القديمة اللي متسجلة قبل كده بتفضل شغالة، فسوليد وركس مش بيتكسر. أي خطوة تفشل (fetch / pull / build / regasm) بتوقف السكربت عندها وتستنى ضغطة زرار عشان تقرا السبب.

**`update.log`**: سطر بكل خطوة بالتاريخ والوقت والنتيجة — أول حاجة تبص عليها لو حاجة مشت غلط.

**ملحوظة عن النسخ في وضع الـzip:** النسخ بيتم بـ`robocopy` بـ`/E /XD bin obj .vs /R:1 /W:1` — يعني `bin` و`obj` و`.vs` مش بيتلمسوا خالص، لأن سوليد وركس لو كان فاتح بيبقى محمّل `ZayedLaserStudio.dll` من `bin\` والنسخ فوقه بيفشل (robocopy exit 8)، والـexit codes من 0 لـ7 كلها **نجاح** (1 = ملفات اتنسخت، 2 = ملفات زيادة، 3 = الاتنين). السكربت بيعتبر الفشل بس من 8 وطالع، وبيطبع رقم الـcode في النافذة وفي اللوج، ولو الرقم 8+ بيطبع كمان آخر رسالة من robocopy نفسه ويقولك تقفل أي برنامج فاتح الملفات (Visual Studio / سوليد وركس / antivirus).

> لو `git pull --ff-only` رفض لأن عندك تعديلات محلية، السكربت بيقولك بالحرف: `git status` بعدها `git stash` وبعدها شغّله تاني.

---

## 7) إزاي تسجّل

- كليك يمين على **`register.bat`** ← **Run as administrator**.
  بيعمل `RegAsm /codebase` على الـDLL ويكتب مفاتيح:
  `HKLM\SOFTWARE\SolidWorks\Addins\{9D6A4E12-...}` و `HKCU\Software\SolidWorks\AddInsStartup\{9D6A4E12-...}`.
- اقفل سوليد وركس وافتحه تاني. لازم يظهر تاب **Zayed Laser** + أيقونة **Zayed Laser Studio** في الـTask Pane.
- للتشيل: **`unregister.bat`** كـadministrator، وبعدها امسح `HKCU\Software\SolidWorks\AddInsStartup\{9D6A4E12-...}` لو حابب.
- لو التاب مش ظاهر: سوليد وركس ← `Tools > Add-Ins` ← دوّر على **Zayed Laser Studio** وعلّم على الـcheckbox.

---

## 8) حاجات في الـAPI لسه محتاجة تأكيد على جهازك

مش هنخمّن. النقط دي اتراجعت بالعين مش بالبيلد (مفيش سوليد وركس ولا Windows في بيئة الشغل):

1. **نوع إرجاع `ActiveDocChangeNotify` و `FileNewNotify2`**: الكود الحالي بيعرّفهم `int` ويرجّع `0`. لو المترجم قال `No overload for 'OnActiveDocChange' matches delegate ...`، الحل: شيل `int` من التوقيع وخليها `void` وشيل `return 0;`.
2. **`CreateCommandGroup2` / `AddCommandItem2` / `CommandTabBox.AddCommands`**: التوقيعات مكتوبة زي ما هي في التوثيق لـ2024، بس محتاجة تتأكد بالبيلد.
3. **`DisplayWindowFromHandlex64`**: موجود على `ITaskpaneView` في 2016+؛ لو الـinterop على جهازك أقدم استخدم `DisplayWindowFromHandle`.
4. **`File.Replace`**: لو فشل على جهازك (سياسات شركة/antivirus) فيه fallback جوه الكود، فمش مشكلة.
5. **`ISketchManager.CreateLine`** — أقدم وأوسع دالة لرسم خط في اسكتش (في `CreateLine2` كمان). لو الـinterop عندك مش لاقيها، بدّلها بـ`CreateLine2` بنفس الترتيب.
6. **`IModelDocExtension.GetLastFeatureAdded`** — بتستخدم لإعادة تسمية الاسكتش بعد قفله. لو مش موجودة في نسبتك، التسمية بتتخطى والقص بيكمل.
7. **`IFeature.IsSuppressed2(0, null)`** — فيها fallback لـ`IsSuppressed()`.
8. **`FeatureCutThin2`** بنفس التوقيع القديم بس بمقاسات الكيرف من المولّد. لو سوليد وركس رفض الـmid-plane (`RevThinDir = 2`)، جرّب `1`.
9. **`SelectByID2("Front Plane", "PLANE", ...)`** — الاسم الإنجليزي الافتراضي؛ لو الويندوز عربي والقالب اسمه مختلف، حدّد المستوى بنفسك قبل تشغيل الأداة.

## 9) مجلد `devcheck/`

ثلاثة مشاريع اختبار بتشتغل بـ`dotnet run` من غير سوليد وركس (محتاجة .NET 8 على أي نظام، ومش جزء من الإضافة):

- `SettingsTest` — مفيش BOM، القراءة مش بتكتب، الملف التالف بيتنقل، والقيم المضروبة بتتصلّح (17 فحص).
- `PatternChecks` — فحص هندسي كامل لمولّد الأنماط (32 فحص).
- `FlatBentChecks` — ترتيب القص في الـconfigs والتحقق والفشل الجزئي (16 فحص بـhost مزيّف).
- `DxfChecks` — الـDXF: الطبقات، الوحدات، مقاس الورقة، الشق كخط مركزي (24 فحص).
- `PatternDump` — بيطلّع إحداثيات الأنماط كـJSON عشان تترسم وتتشاف بالعين.
