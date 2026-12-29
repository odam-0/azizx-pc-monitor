# Privacy

_Last changed: 2026-12-30. O'zbekcha matn pastda._

**Azizx PC Monitor** has no accounts, no advertising and no usage statistics. Settings, game history and logs stay on your computer (`%APPDATA%\PC Monitor`, `Documents\PC Monitor`, and `error.log` in the program folder).

## Error reports

They are off until you answer "Yes" to the question after the first start. Switch them on or off under Settings > General > "Send error reports".

| Sent | Not sent |
|------|----------|
| Type and text of the error | Your name, the names of the user account and the computer |
| Places in the program's own code where it happened | Files, folders and their paths |
| Version of the program | List and history of your games, sensor values |
| Version of Windows | Screenshots, passwords, keys |

Paths, names in quotes, e-mail and IP addresses are cut out of the error text before it is sent, and once more on the server. This is done
by pattern, so an unusual error text could still contain a word from your computer.

**Way of a report:** your computer, then a small server of the author at Cloudflare, then a private Telegram chat that only the author reads.
Like every internet connection, this one shows Cloudflare your IP address. The author's server uses it for a minute, in memory, to stop floods. It does
not store it and does not put it in the report. The server keeps only a code of the error and how often it came, for 90 days.
The message in Telegram stays until the author deletes it. Reports have no user number, so they cannot be matched to a person.
They are used only to fix errors and are not sold or given to anyone else.

## Other connections

- **New versions:** once a day the program asks GitHub for the newest version number. Off: Settings > General.
- **Ping:** one small packet a second to `1.1.1.1` or the address you set, only while the Ping row is on.
- **PawnIO:** the setup downloads the driver from its GitHub page if you leave its box ticked.

Questions: [open an issue](https://github.com/odam-0/azizx-pc-monitor/issues).

## O'zbekcha

**Azizx PC Monitor** dasturida akkaunt, reklama va foydalanish statistikasi yo'q. Sozlamalar, o'yinlar tarixi va jurnallar kompyuteringizda qoladi.

Xato hisoboti siz "Ha" demaguningizcha yuborilmaydi. Sozlamalar > Umumiy > "Xato hisobotini yuborish" orqali yoqiladi yoki o'chiriladi.

- **Yuboriladi:** xato turi va matni, dastur kodining qayerida bo'lgani, dastur versiyasi, Windows versiyasi.
- **Yuborilmaydi:** ismingiz, foydalanuvchi va kompyuter nomi, fayllar va ularning yo'li, o'yinlar ro'yxati va tarixi, sensor qiymatlari, ekran rasmi, parollar.

Yo'llar, qo'shtirnoq ichidagi nomlar, email va IP manzillar xato matnidan yuborishdan oldin va serverda yana bir marta o'chiriladi. Bu andoza
bo'yicha qilinadi, shuning uchun g'ayrioddiy xato matnida kompyuteringizdagi biror so'z qolib ketishi mumkin.

Hisobot muallifning Cloudflare'dagi kichik serveri orqali faqat muallif o'qiydigan Telegram chatiga boradi. IP manzilingizni Cloudflare ko'radi,
muallif serveri uni bir daqiqa xotirada ishlatadi, saqlamaydi va hisobotga yozmaydi. Serverda xato kodi va soni 90 kun turadi, Telegram'dagi
xabar muallif o'chirguncha qoladi. Hisobotlar faqat xatoni tuzatish uchun, hech kimga sotilmaydi va berilmaydi.
