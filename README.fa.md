<div dir="rtl">

# AccountWindow

هر اکانت، پنجرهٔ خودش؛ جابه‌جایی با یک کلیک.

## دانلود مستقیم نسخهٔ ۰٫۱٫۵

| سیستم‌عامل | بستهٔ اجرایی |
| --- | --- |
| ویندوز | [ZIP برای x64](https://github.com/ehsandaryaei/account-window/releases/download/v0.1.5/AccountWindow-0.1.5-windows-x64.zip) |
| مک | [ZIP برای Apple Silicon](https://github.com/ehsandaryaei/account-window/releases/download/v0.1.5/AccountWindow-0.1.5-macos-arm64.zip) · [ZIP برای Intel](https://github.com/ehsandaryaei/account-window/releases/download/v0.1.5/AccountWindow-0.1.5-macos-x64.zip) · [راهنمای نصب مک](#نصب-و-اولین-اجرا-روی-مک) |
| لینوکس | [TAR.GZ برای x64](https://github.com/ehsandaryaei/account-window/releases/download/v0.1.5/AccountWindow-0.1.5-linux-x64.tar.gz) · [TAR.GZ برای ARM64](https://github.com/ehsandaryaei/account-window/releases/download/v0.1.5/AccountWindow-0.1.5-linux-arm64.tar.gz) |

### نصب و اولین اجرا روی مک

1. برنامهٔ رسمی [ChatGPT برای مک](https://chatgpt.com/download/) را نصب کن. AccountWindow پایتون و Tk را همراه خود دارد.
2. بستهٔ مناسب را از ردیف مک در جدول بالا دانلود کن. برای **MacBook Air M1 2020** و بقیهٔ مک‌های Apple Silicon، بستهٔ **ARM64** را بگیر. برای مک Intel، بستهٔ **x64** را بگیر. اگر مطمئن نیستی، از منوی  وارد **About This Mac** شو.
3. فایل ZIP را در Finder استخراج کن، `AccountWindow.app` را به **Applications** منتقل کن و از همان‌جا بازش کن.
4. اگر macOS پیام **Apple could not verify** را نشان داد، این نسخهٔ آزمایشی Notarization اپل ندارد. قبل از باز کردن، در Terminal دستور `shasum -a 256` را با مسیر ZIP دانلودشده اجرا کن و هش را با [فایل SHA-256 انتشار](https://github.com/ehsandaryaei/account-window/releases/download/v0.1.5/SHA256SUMS-0.1.5.txt) مقایسه کن. اگر هش مطابق بود و به فایل اعتماد داری، در هشدار **Done** را بزن و در **System Settings → Privacy & Security** گزینهٔ **Open Anyway** را برای AccountWindow انتخاب کن. در پیام بعدی **Open** را بزن. [راهنمای Gatekeeper اپل](https://support.apple.com/en-us/102445)

   ![هشدار باز نشدن AccountWindow در مک، با دکمهٔ Done در پایین](assets/macos-gatekeeper-warning.png)

5. برای سوییچ پنجره‌ها، در **System Settings → Privacy & Security → Accessibility** دسترسی **AccountWindow** را فعال کن. وقتی برنامه برای کنترل **System Events** درخواست می‌دهد، **Allow** را بزن. اگر قبلاً درخواست را رد کرده‌ای، آن را در **Privacy & Security → Automation** بررسی کن. [راهنمای Accessibility](https://support.apple.com/en-us/guide/mac-help/mh43185/mac) · [راهنمای Automation](https://support.apple.com/en-us/guide/mac-help/mchl108e1718/mac)
6. حساب اول را در AccountWindow اضافه کن و در پنجرهٔ ChatGPT وارد آن شو. بعد از کامل شدن ورود، حساب دوم را اضافه کن. برای جابه‌جایی از **Open / Switch** استفاده کن. اگر AccountWindow برنامهٔ ChatGPT را پیدا نکرد، با **Choose ChatGPT** فایل `ChatGPT.app` را انتخاب کن.

![منوی تیرهٔ گزینه‌های اکانت در AccountWindow با یک حساب نمایشی](assets/preview.png)

برنامه‌ای مستقل و غیررسمی برای مدیریت پنجره‌های اکانت‌های برنامهٔ ChatGPT/Codex. نسخهٔ ویندوز و نسخه‌های آزمایشی مک و لینوکس در دسترس‌اند.

## شروع

۱. فایل ZIP نسخهٔ ویندوز را کامل در یک پوشه استخراج کن.

۲. فایل `AccountWindow.exe` را اجرا کن و از انتخابگر زبان، فارسی را انتخاب کن.

۳. با «افزودن پروفایل‌های موجود» حساب‌های لانچر قبلی را بدون جابه‌جایی اطلاعات اضافه کن؛ یا «افزودن اکانت» را بزن و ورود را در برنامهٔ اصلی انجام بده.

۴. روی «سوییچ به اکانت» کلیک کن. حساب‌های دیگر باز می‌مانند. برنامه فقط وقتی موفقیت را اعلام می‌کند که پنجرهٔ مقصد واقعاً فعال شده باشد.

«بررسی هویت» پاسخ سرویس اصلی همان پروفایل را با اطلاعات ورود ذخیره‌شده مقایسه می‌کند. مشخصات روی کارت، هویت ذخیره‌شده است؛ جای بررسی آنلاین اعتبار حساب را نمی‌گیرد.

برای حذف یک اکانت از فهرست، منوی «⋯» روی کارت آن را باز کن و «حذف از فهرست» را بزن. فایل‌های پروفایل، اطلاعات ورود و تاریخچهٔ چت حفظ می‌شوند و پنجرهٔ باز اکانت باز می‌ماند.

## نگهداری اطلاعات

تنظیمات این برنامه در مسیر محلی `LocalAppData/AccountWindow` نگهداری می‌شود و وارد کد یا بستهٔ انتشار نمی‌شود. اطلاعات ورود، چت‌ها و دیتابیس‌ها را برای گزارش خطا ارسال نکن؛ از «ابزارها ← ذخیرهٔ گزارش بررسی» استفاده کن.

پوشه‌های اصلی پروفایل‌ها را حفظ کن. نسخه‌های بازیابی ورود، پشتیبان کامل تاریخچه نیستند. فایل‌های پیوست و تاریخچه ممکن است به همان پوشه‌ها وابسته باشند.

این نسخهٔ اولیه برای ویندوز x64 است و امضای ناشر ندارد. جداسازی پروفایل‌ها، محدودیت دسترسی فایل‌ها در یک کاربر ویندوز ایجاد نمی‌کند. فقط فایل‌هایی را بین حساب‌ها مشترک کن که مجوز استفادهٔ مشترک دارند.

بستهٔ اجرایی مک و لینوکس را از [صفحهٔ انتشار GitHub](https://github.com/ehsandaryaei/account-window/releases) دانلود کن. این بسته‌ها پایتون را همراه خود دارند. روش اجرا و مراحل آزمون دو اکانت در [راهنمای نسخهٔ آزمایشی](docs/desktop-compatibility.md) آمده‌اند.

راهنمای ساخت، محدودهٔ تست‌ها و جزئیات فنی در [راهنمای انگلیسی](README.md) آمده است.

</div>

## پس از آپدیت برنامهٔ اصلی

پنجره‌های باز حتی روی نسخهٔ قبلی دوباره استفاده می‌شوند. پس از خروج کامل از اکانت، اجرای بعدی با نسخهٔ فعلی انجام می‌شود. هیچ حسابی اجباری بسته نمی‌شود و داده‌های پروفایل جابه‌جا نمی‌شوند. اگر ویندوز فایل اجرایی نسخهٔ قبلی را حذف کرده باشد، ابتدا از همان اکانت خروج کامل کنید و دوباره آن را باز کنید.
