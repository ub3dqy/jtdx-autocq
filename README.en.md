# AutoCQ · UB3DQY — for JTDX

[Русский](README.md) · [Download AutoCQ](https://github.com/ub3dqy/jtdx-autocq/releases/latest) · [User guide](USER-GUIDE.en.md) · [AutoCQ on UB3DQY](https://ub3dqy.com/ru/read/5/)

**AutoCQ keeps JTDX working after a contact ends.** It can answer the next caller or call CQ again. You decide whom to call, how long to wait and how long the session lasts. AutoCQ supports FT8 and FT4.

You could let it work for an hour, answering callers and looking for another station when nobody replies. Or enable monitoring: AutoCQ watches for wanted countries and callsigns, and also answers stations that call you.

![Sample settings and queue in AutoCQ by UB3DQY. The app interface is in Russian.](docs/autocq-demo.png)

## What AutoCQ can do

- **Continue after each QSO.** Answer callers, return to CQ and alternate CQ with calling another station.
- **Finish the exchange.** If the other station repeats the same report after your RR73 or 73, AutoCQ repeats the sign-off. If the number changes, AutoCQ sends your own report from this contact once more. Reports to other operators do not affect your reply.
- **Work to a timer.** Finish the current contact and handle available queued callers when time runs out.
- **Follow your preferences.** Prioritize selected DXCC entities, skip excluded entities and answer new stations first when several call together.
- **Keep a queue.** If a waiting caller sends a report to another operator, AutoCQ saves the caller’s place and tries again later. [How the queue works](USER-GUIDE.en.md#5-the-station-queue).
- **Make a manual call while monitoring.** Choose an interesting station outside the target list. After that contact, AutoCQ resumes monitoring with the same settings and time remaining.
- **Watch for wanted stations.** Match DXCC entities, callsigns, patterns and slash suffixes against fresh CQ, 73, RRR or RR73. Return to receive after the contact or attempt limit.
- **Find stations for HAMLOG awards.** Pick the awards you want and AutoCQ listens for stations that fit their published rules.
- **Find expeditions and rare stations.** See announcements and recent spots for DX trips, field activations, rare RDA districts, and wanted DXCC entities. [Start a search](USER-GUIDE.en.md#expeditions-and-rare-stations)
- **Answer incoming calls in every mode.** A station calling you takes priority over the next CQ or outgoing call. Fresh calls from stations you have already worked can join the queue. AutoCQ skips stations on your DXCC exclusion list.
- **Update from the application.** Notify you about new releases and show download percentage, transferred size, speed and estimated time remaining. Install when you choose.
- **Keep monitoring after an interrupted call.** If JTDX stops because it missed a decode or the station answered someone else, AutoCQ blocks an automatic restart. AutoCQ can select that station again on a fresh CQ or RR73. The five-minute pause starts only at the configured unanswered call limit. [How retries work](USER-GUIDE.en.md#stations-that-did-not-answer)

Audio, radio control, filters and left-pane clearing remain JTDX settings. The current interface is in Russian; the guide translates the button labels.

If retuning stops a session, AutoCQ shows the old and new frequencies and the difference in hertz. The reason appears in the main window and the log.

## What you need

**64-bit Windows**, .NET Framework 4.x and **JTDX 2.2.160-32A-rc10 Win64**. Check both `32A` and `64-bit` in the build name. Other rc10 variants are not compatible.

You can use a SunSDR or another radio that already works with JTDX. The built-in JTDX log is supported; external logging has been tested with LogHX. **When using LogHX, start JTDX from its icon in LogHX.**

## Getting started

1. Install [JTDX 32A, 64-bit](https://ub3dqy.com/downloads/jtdx/2.2.160-rc10/jtdx-2.2.160-32A-rc10-win64.exe.zip). Set up your callsign, audio and radio, check normal operation, then close JTDX.
2. Open the [latest AutoCQ release](https://github.com/ub3dqy/jtdx-autocq/releases/latest), expand **Assets** and download **JTDX-AutoCQ-…-win64.zip**, rather than “Source code”.
3. In File Explorer, right-click the ZIP and choose **Extract All**. Put AutoCQ in its own folder, for example under Documents. Run it from the extracted folder.
4. Open **JTDX-AutoCQ.exe** and click **«1. Подготовить»** (Prepare). On first use, check the path to `jtdx.exe`, click **«Подготовить JTDX»** (Prepare JTDX), then **«Продолжить»** (Continue). Approve a Windows permission prompt if needed.
5. Start JTDX as usual, **through LogHX** if that is your logger. Choose a band and FT8 or FT4. Wait for the frequency to appear in AutoCQ.
6. Set a duration and click **«2. Включить автомат»** (Enable automatic operation). For a first check, try 5 minutes, 2 call attempts and 2 sign-off retries after no reply.

Setup installs the JTDX integration and keeps the original executable beside it. Ordinary installation no longer needs Node.js or commands. See the [user guide](USER-GUIDE.en.md) for screenshots and common questions. **«Как пользоваться»** opens the Russian offline guide; the English guide is in the same folder.

![First-use JTDX setup](docs/setup-demo.png)

To preview without a radio, run `JTDX-AutoCQ.exe --demo`. Demo mode uses sample data and never transmits.

## Monitoring wanted stations

**«Приоритетные DXCC»** (DXCC priorities) and **«Цели мониторинга»** (Monitoring targets) each have their own named profiles. Enter a name and click **«Сохранить профиль»** (Save profile). To switch, select a name, click **«Загрузить»** (Load), then **«Применить»** (Apply).

To add current priorities to your targets, click **«Цели мониторинга» → «Добавить приоритетные DXCC» → «Применить»**. AutoCQ skips duplicates and excluded entities. [How profiles work](USER-GUIDE.en.md#priority-and-monitoring-profiles)

Open **«Цели мониторинга»** (Monitoring targets) to select DXCC entities, callsigns, patterns or slash suffixes. To look only for `/P` and `/MM`, check those two boxes and leave the other targets empty. Each full callsign counts separately. [Examples and other suffixes](USER-GUIDE.en.md#callsigns-with-slash-suffixes)

Click **«Применить»** (Apply). Enable **«Режим мониторинга»**, then **«2. Включить мониторинг»**. AutoCQ waits for fresh CQ, 73, RRR or RR73 from matching stations in the left pane. For a sign-off, the sender is selected.

If the sender also gives someone else a report in that period, AutoCQ marks the station **«Занят другой связью»** (Busy) and keeps looking. A fresh CQ or sign-off in a later period makes the station eligible again. This also applies to DXCC priorities.

**«Одна связь на цель на диапазоне»** means one contact per selected target per band. If Japan is a DXCC target and your log already contains a Japanese contact on 20 m, that country target is complete on 20 m. Clear the checkbox to call more Japanese stations on that band. Exact callsign and pattern targets are checked against their own matches. DXCC exclusions also apply.

When another station calls you, AutoCQ answers regardless of the monitoring targets. Calls received during a QSO stay in the queue. AutoCQ finishes the current contact, answers callers and resumes monitoring. This also works when a new call arrives alongside the final 73. The one-contact-per-target limit and the pause after reaching the call limit do not block an incoming caller. DXCC exclusions still apply.

![Answering a repeat caller while skipping a station on the DXCC exclusion list](docs/monitor-callers-demo.png)

If JTDX ends a call because the frequency is occupied or the other station answers someone else, AutoCQ returns to receive. Monitoring keeps its original end time.

Spotted an interesting station outside your targets? While monitoring is listening, double-click its message in JTDX. You can also select it in AutoCQ's **«Станции из левого окна JTDX»** tab and click **«Позвать выбранную»** (Call selected). After the contact or the unanswered-call limit, monitoring resumes with the original settings and time remaining. The manual choice applies once; DXCC exclusions still apply.

![Calling a station manually while monitoring remains active](docs/monitor-manual-demo.png)

## Expeditions and rare stations

Open **«Журнал и дипломы → Экспедиции и редкие станции»** (Logbook and awards → Expeditions and rare stations). Choose what you want to find, such as DX trips, POTA parks, WWFF areas, SOTA summits, WWBOTA bunkers, or rare RDA districts. Use **«Диапазон списка»** (List band) above the table. Each row shows the source, frequency, and age of the spot. Turn on **«Кластеры LogHX»** (LogHX clusters) to include spots from your connections in LogHX.

DXSPOT adds recent FT8 and FT4 spots and expedition announcements posted by the operators. [DXSPOT](https://dxspot.ru/)

The status above the table shows when a source failed to respond or has no recent FT8 or FT4 spots. AutoCQ also looks for POTA and WWFF references in DX cluster spots while their feeds are unavailable.
If WWFF Spotline does not respond, AutoCQ requests recent WWFF spots from Spothole. [Spothole](https://s50clx.si/)

Click **«Начать поиск»** (Start search) while JTDX is receiving. AutoCQ calls a match after JTDX decodes it on the current band. Spots from other bands help you decide where to tune in JTDX. [Details and sources](USER-GUIDE.en.md#expeditions-and-rare-stations)

![Expedition, field activation, and rare station search in the AutoCQ demo](docs/expeditions-demo.png)

## Main logbook, profiles and session results

Open **«Журнал и дипломы»** (Logbook and awards) to select your LogHX logbook or an ADIF export from another program. AutoCQ uses that history, including voice and contacts made through other software. In **«Подбор целей DXCC»** (Find DXCC targets), select a band and tick the entities that you still need on that band.

Open **«Дипломы HAMLOG»** (HAMLOG awards) and click **«Обновить каталог»** (Update catalog). AutoCQ downloads the published conditions and turns them into search rules. Use **«Полученные из кабинета…»** (Received awards from my account) to import saved pages of awards you've already received. Those awards become unavailable for selection.

Tick the awards you want and choose **«Журнал и дипломы → Мониторинг дипломов»** (Logbook and awards → Award monitoring). AutoCQ listens on the current band and calls stations that fit. For a Tula Oblast award, it looks for callsigns from Tula Oblast. Credit, points and award issuance stay in your HAMLOG account. [How to prepare awards and start monitoring](USER-GUIDE.en.md#search-for-hamlog-award-contacts)

![Selecting HAMLOG awards to monitor](docs/awards-demo.png)

The same menu lets you save settings under a name and check **«Итоги сеанса»** (Session results). The results show final confirmations and which records were found in your main logbook. If a callsign remains in the left list, select it and click **«Почему пропущена?»** (Why was this station skipped?).

![Finding DXCC targets using the main logbook](docs/dxcc-targets-demo.png)

## Control IC‑7300 power from your PC

Leave the supply on and the USB cable connected. Start LogHX with OmniRig Rig 1 and open AutoCQ. Click **«Питание IC-7300» → «Включить IC-7300»** (Power on) at the top. Once you see the frequency and receive status, click **«1. Подготовить»** (Prepare) and start JTDX from LogHX.

When finished, stop automation, check that transmission has ended and turn the radio off in the same window. No website sign-in is required. [Set up and check power control](USER-GUIDE.en.md#ic-7300-power)

![Power on option when the IC-7300 does not respond](docs/ic7300-power.png)

## IC-7300 desktop meters

Open **«Приборы IC-7300»** (IC-7300 meters) and select **«Поверх окон»** (Always on top). The panel shows frequency, mode, RX/TX, output (Po) and SWR. Peak readings stay visible on receive.

Below the meters, one click on **BYPASS** switches the IC-7300 tuner on or off. The button label shows the next action. One click on **TUNER · Настроить** starts matching with a brief transmission. Check the Bypass LED on an external tuner. [Reading the tuner status](USER-GUIDE.en.md#bypass-and-tuner)

An alarm blocks tuning and leaving bypass until you reset protection. If you end **Tune in JTDX** between calls, monitoring continues only after AutoCQ confirms receive on the original frequency. [How AutoCQ checks receive](USER-GUIDE.en.md#after-tune-in-jtdx)

**Stop automation and wait for receive before changing the dial frequency.** In every FT8 and FT4 mode, AutoCQ checks the session frequency against the IC-7300 via OmniRig Rig 1. On the first mismatch it stops automation and sends Halt TX to JTDX, even if JTDX still shows the original dial. The log shows both frequencies and the difference in hertz. [What to do after a stop and where to find tuning commands](USER-GUIDE.en.md#ic-7300-transmit-protection)

**Transmit protection** stays active with the panel closed. It also trips at SWR 2.0 or above, or after two seconds of zero output by default. Adjust these limits in **«Настройки защиты»**. Frequency checks remain active regardless of these settings.

**«Повтор опроса» (Retrying)** means the IC‑7300 replied but some readings are late. When frequency and RX/TX state match JTDX, AutoCQ allows up to one more second to collect the readings. No action is needed. Automation continues if the checks pass. With USB recovery enabled, the link check also runs when SWR and power protection is set to warnings only.

![Retrying the IC‑7300 meter check](docs/ic7300-meters-retry.png)

If automation stops because readings are late, open **«Журнал и дипломы → Разбор сеанса»** (Review a session) and check **«Задержки и остановки»** (Delays and stops). Select a row to see the OmniRig polling stage, JTDX response time or receive confirmation from the IC-7300. [How to read the timings](USER-GUIDE.en.md#stop-timing)

**If USB drops during transmission, check TX on the IC-7300 immediately.** The stop request may never reach the radio. Stop TX manually if it continues. The start lock survives an AutoCQ restart. Remote operation requires an independent way to stop TX.

The meter window shows the current step and countdown. Only when you are at the radio, have seen the green TX/RX light yourself and have disabled the amplifier, click **«Передачу снял вручную — восстановить связь»** (I stopped TX manually — restore the connection). Automation stays off. [Recovery guide](USER-GUIDE.en.md#usb-recovery-and-jtdx-startup)

**If you see RX but Reset protection is unavailable**, read the red banner. When OmniRig responds late, AutoCQ checks receive, CAT, frequency and JTDX audio again. Once the checks pass and you have resolved the cause, reset the alarm manually.

![Meter window showing the countdown and local recovery button](docs/ic7300-meters-recover.png)

![IC-7300 panel during a simulated transmission](docs/ic7300-meters.png)

## IC‑7300 station panel

Open the [station panel](https://ub3dqy.com/en/account/remote/) on a phone or computer to see the current DX call, TX state and time remaining. You can start AutoCQ, pause after a QSO, resume or halt TX. With an IC‑7300 you can also turn the radio on or off, change bands and adjust RF POWER. Enable access on the station PC first. [Link your station](USER-GUIDE.en.md#remote-control)

After powering on your IC‑7300 from your phone, [let AutoCQ reconnect JTDX](USER-GUIDE.en.md#restoring-cat-in-jtdx). If the dot beside the frequency stays red, AutoCQ retries the connection. Start becomes available once JTDX sees the radio, both frequencies match and the station is receiving. You decide when to start.

**Switching from RS‑BA1 to FT8 or FT4.** Close the Icom panel with **File → Exit**, leaving the radio on receive. Click **«1. Подготовить»** (Prepare), wait for AutoCQ to record the frequency, then start JTDX. AutoCQ restores USB‑D, FIL1 and a 3.2 kHz passband. It also clears an offset of exactly +55 Hz from the standard dial frequency, even if it dates back to the previous session. For instance, on 20 m FT8 you can leave the dial at 14.074055 MHz. After startup it should read 14.074000 MHz. RF POWER stays as set. [Step-by-step check](USER-GUIDE.en.md#usb-recovery-and-jtdx-startup)

![AutoCQ verified USB-D and FIL1 and returned the dial to 14,074,000 Hz](docs/ic7300-usb.png)

**If OmniRig freezes.** Enable USB recovery once under **«Журнал и дипломы → IC‑7300 · USB и запуск JTDX»**. AutoCQ remembers the radio and port. If OmniRig fails to respond within 12 seconds, AutoCQ stops automation. If the request returns an error or the port is busy, AutoCQ checks again after 4 seconds. The window shows the reason for the wait and any time left in the post-TX pause. Click **«СТОП»** to cancel further attempts. [How recovery works](USER-GUIDE.en.md#usb-recovery-and-jtdx-startup)

![Checking OmniRig again during the post-transmit pause](docs/ic7300-retry.png)

**After a USB dropout**, AutoCQ checks the radio itself and the JTDX audio session. With USB recovery enabled, it can reopen the OmniRig port and restart JTDX once on receive if audio fails to return. LogHX stays open. Wait for two matching checks of receive, audio and frequency. Check decoding and the Pwr slider before you restart automation.

![Checking CAT and audio after JTDX restarts](docs/ic7300-recovery.png)

To use **Reconnect USB** on your phone, enable remote control separately each time you open AutoCQ.

Under **«Журнал и дипломы → IC-7300 · USB и запуск JTDX»** you can save the JTDX Pwr slider level you have tested. [Set up USB recovery and JTDX startup](USER-GUIDE.en.md#usb-recovery-and-jtdx-startup)

![Web controls with Reconnect USB](docs/remote-panel.en.png)

## Listening, pausing and reviewing a session

- **Pause after a QSO.** Finish the current exchange, leave JTDX receiving, and resume with the same time remaining and queue. [How to pause](USER-GUIDE.en.md#pause-after-a-qso)
- **Listening watch.** Get alerts for wanted callsigns, locators and expeditions from JTDX decodes and spot feeds. [Set up the listening watch](USER-GUIDE.en.md#listening-watch)
- **Where am I heard?** See which receivers reported your FT8 and FT4 signals in the last hour. [PSK Reporter reception reports](USER-GUIDE.en.md#where-am-i-heard)
- **JTDX decoding.** Compare decode duration, finish timing and lost audio blocks after changing a setting. [Compare measurements](USER-GUIDE.en.md#jtdx-decoding)
- **Review a session.** See AutoCQ commands and JTDX transmissions in order, save the trace, and compare settings offline. [Review a recorded session](USER-GUIDE.en.md#review-a-session)
- **Export contacts to LogHX.** Save verified JTDX records in a separate ADIF file for import into LogHX. [Recover missing contacts](USER-GUIDE.en.md#export-contacts-to-loghx)

## Updates

Version 0.9.6 introduces **«Обновления»** (Updates). AutoCQ checks GitHub at startup and daily while open. A new version highlights the button and shows a notification. You can disable automatic checks.

Checking and downloading can happen during operation. To install, finish the contact and close JTDX, then click **«Обновить и перезапустить»** (Update and restart). LogHX can stay open. AutoCQ updates its files and the JTDX integration when needed. Launch JTDX from LogHX afterwards. The queue, AutoCQ settings and JTDX profile are preserved.

During downloading, the bar fills as the file arrives. It shows the received and total size, speed and estimated time remaining. At 100%, AutoCQ separately verifies the archive and prepares the installation files. If the server does not provide a total size, the window shows received bytes and elapsed time.

![Example of the new AutoCQ download indicator](docs/updates-download-demo.png)

**To upgrade from 0.9.5 or earlier**, close JTDX and AutoCQ, download the new archive and extract it over the previous folder. Open the new `JTDX-AutoCQ.exe` and click Prepare. AutoCQ will update the JTDX integration.

## Author and website

AutoCQ is developed by amateur radio operator **UB3DQY**. Visit [ub3dqy.com](https://ub3dqy.com/) for the author's radio projects and the [AutoCQ page](https://ub3dqy.com/ru/read/5/) for an overview and installation information.

The author's callsign appears at the top of the application. Click it to open **«О программе»** (About), where you can find the version, website, project description, source code and releases. The link at the bottom of the main window opens the author's website directly.

![About AutoCQ: author UB3DQY and project links](docs/about-demo.png)

![AutoCQ Updates window](docs/updates-demo.png)

## Help, bugs and ideas

Click **«Сообщить об ошибке»** (Report a bug) when something goes wrong. AutoCQ captures the preceding 20 minutes of diagnostics. Describe what happened and choose where to send the report.

- **«Отправить в поддержку»** (Send to support) sends your description and diagnostics to the private staff area at ub3dqy.com. You can send it without an account.
- **«Отправить и открыть GitHub»** (Send and open GitHub) sends the diagnostics to the private area and opens an issue draft with your description and report number. Sign in to GitHub to review and publish it.

![Report window with a sample description](docs/bug-report-demo.png)

- [Report a bug or suggest a feature](https://github.com/ub3dqy/jtdx-autocq/issues/new/choose) using the English or Russian forms.
- [Ask a question or share experience](https://github.com/ub3dqy/jtdx-autocq/discussions).
- [Contributing](CONTRIBUTING.md).

A free GitHub account is required to post in Issues or Discussions. If you post manually, add your version, a description and a short log excerpt around the event.

## Download JTDX 2.2.160-rc10 for Windows

| JTDX build | Use |
| --- | --- |
| [32A, 64-bit](https://ub3dqy.com/downloads/jtdx/2.2.160-rc10/jtdx-2.2.160-32A-rc10-win64.exe.zip) | **Required for AutoCQ** |
| [32A, 32-bit](https://ub3dqy.com/downloads/jtdx/2.2.160-rc10/jtdx-2.2.160-32A-rc10-win32.exe.zip) | Standalone JTDX |
| [Standard, 64-bit](https://ub3dqy.com/downloads/jtdx/2.2.160-rc10/jtdx-2.2.160-rc10-win64.exe.zip) | Standalone JTDX |
| [Standard, 32-bit](https://ub3dqy.com/downloads/jtdx/2.2.160-rc10/jtdx-2.2.160-rc10-win32.exe.zip) | Standalone JTDX |

[Original EcoAlfa page](https://ecoalfa.org/recursos/jtdx.4/) — login required. [Release notes and installer SHA-256 checksums](https://ecoalfa.org/recursos/jtdx.4/updates#resource-update-7). See also [ub3dqy.com](https://ub3dqy.com/ru/read/5/).

SHA-256 of the extracted `jtdx-2.2.160-32A-rc10-win64.exe` installer:
`67276B42561E3D1722BACABBA39B8B467C21BDFB73E4EEBFD832AB6152122574`.
Each AutoCQ release includes its archive checksum in `SHA256SUMS.txt`; the built-in updater verifies it automatically.

The award document reader uses PdfPig and .NET libraries. [PdfPig license](docs/pdfpig-license.md) · [.NET license](docs/dotnet-license.md)

## For developers

`build.ps1` compiles with .NET Framework tools. `build.ps1 -Test` runs offline checks; `-JtdxBin` also checks the native patch without starting JTDX or transmitting. Node.js and NASM are only needed for work on native patch sources.

See [AGENTS.md](AGENTS.md) for the release process. Feature releases must update Russian and English documentation, user guides and genuine demo screenshots.

## License

No separate AutoCQ license has been specified yet. JTDX is a project by Igor Chernikov UA3DJY, Arvo Järve ES1JA and the community, distributed under [GNU GPLv3](https://www.gnu.org/licenses/gpl-3.0.html). [JTDX source](https://github.com/jtdx-project/jtdx).
