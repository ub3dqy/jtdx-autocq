# Using AutoCQ

Guide for AutoCQ 0.9.84 · **UB3DQY** · [Русский](USER-GUIDE.md) · [Project overview](README.en.md)

AutoCQ lets JTDX continue after each contact. It remembers callers while you are busy, then answers the next station or calls CQ again. You choose the session length and selection rules.

Monitoring works differently: JTDX listens until a wanted country or callsign appears, calls that station, then returns to receive. The application interface is currently in Russian; this guide includes the labels you will see.

## 1. Downloads

Get [JTDX 2.2.160-32A-rc10, 64-bit](https://ub3dqy.com/downloads/jtdx/2.2.160-rc10/jtdx-2.2.160-32A-rc10-win64.exe.zip) and the [latest AutoCQ release](https://github.com/ub3dqy/jtdx-autocq/releases/latest).

On GitHub, expand **Assets** and download **JTDX-AutoCQ-…-win64.zip**. The “Source code” archives are for developers. Install JTDX, configure your callsign, audio and radio, check normal operation and close it.

Right-click the AutoCQ ZIP in File Explorer and choose **Extract All**. A separate AutoCQ folder under Documents is convenient. Keep the extracted files together.

## 2. Prepare and start

Open **JTDX-AutoCQ.exe** with JTDX closed. For a first check, choose 5 minutes, 2 call attempts and 2 sign-off retries after no reply. Click **«1. Подготовить»** (Prepare).

If the JTDX integration is missing, this window opens:

![First-use JTDX preparation](docs/setup-demo.png)

Check the path to the installed **jtdx.exe**. Use **«Выбрать файл»** (Choose file) if needed; it is usually in the JTDX **bin** folder. The supported build is **2.2.160-32A-rc10, 64-bit**. Click **«Подготовить JTDX»** (Prepare JTDX), wait for success, then click **«Продолжить»** (Continue). Approve Windows permission if requested.

The original executable is saved beside jtdx.exe. Your callsign, radio, audio, log and window preferences are preserved. This installation step is skipped on future preparations while the integration is current.

Start JTDX. **When using LogHX, launch it from the JTDX icon inside LogHX.** Select a band and FT8 or FT4. The frequency should appear in AutoCQ within a few seconds, occasionally up to 15 seconds.

Keep JTDX **AutoTX** and its native **AutoSelect** enabled. Leave **Single QSO** disabled. Choose your usual filter and left-pane clearing preferences; AutoCQ does not require “Bypass filters” or a permanently full display.

To begin with CQ, clear the JTDX DX callsign and click **«2. Включить автомат»** (Enable automatic operation).

## 3. The main window

![AutoCQ with sample data](docs/autocq-demo.png)

The header shows the connection, frequency, mode, selected station and remaining time. Below it are the current state, settings, start/stop buttons, station queue, received-station list and action log.

**«СТОП — Halt TX»** stops automation and sends an immediate Halt TX command to JTDX. Use the timer for a planned end.

When time runs out, **«Завершаю QSO / очередь»** means the session is still finishing. AutoCQ completes the current exchange and handles available queued callers. Entries marked **«Нет ответа»** (No answer) do not keep the session running. Controls become available once it finishes.

If a frequency, mode or TX period change stops the session, AutoCQ tells you what changed. For a frequency change, it shows both frequencies and the difference in hertz. The reason also appears in the log and session results.

![AutoCQ shows a 40 Hz retune in the status message and log](docs/frequency-stop-demo.png)

**«Как пользоваться»** opens the Russian offline guide. The English offline guide is **docs/user-guide.en.html**. **«Обновления»** opens Updates.

### IC-7300 power

The **«Питание IC-7300»** (IC-7300 power) button appears next to Updates in the main window when OmniRig Rig 1 is set to IC-7300, IC-7300-DATA or IC-7300-DATA-FIL1. This works locally without a website account or USB recovery permission.

1. Leave the power supply on and the USB cable connected. Close RS-BA1. Start LogHX and AutoCQ with the same Windows privileges. Check that LogHX uses OmniRig Rig 1.
2. Open **«Питание IC-7300»**. If the radio display is dark, click **«Включить IC-7300»** (Power on) once. Allow up to 30 seconds for a response. Wait for «IC-7300 на приёме» (Receiving) and check the frequency.
3. Close the power window. Click **«1. Подготовить»** (Prepare) and open JTDX from LogHX. If JTDX is already running, wait for the CAT indicator to turn green. Check reception before starting automation.

![Power on option when the IC-7300 does not respond](docs/ic7300-power.png)

To **turn the radio off**, stop automation and check that transmission has ended. Open «Питание IC-7300», click **«Выключить IC-7300»** (Power off) and confirm. Check that the display goes dark. Losing contact with OmniRig alone cannot confirm shutdown.

If the radio is already on but does not respond, check the USB cable, COM port, CI-V address 94h, 115200 baud and USB Echo Back ON. Click «Проверить» (Check). Power controls are locked while website access is enabled, automation is active, TX is enabled or USB recovery is in progress.

### IC-7300 meters

Click **«Приборы IC-7300»** (IC-7300 meters) on the right of the main window. On a remote desktop, select **«Поверх окон»** (Always on top) and place the panel next to JTDX. You can use it without a website account. If the button is missing, check the radio model in OmniRig Rig 1 and reopen AutoCQ.

Start in receive and compare the frequency, mode and filter with the radio. A green **RX** means the radio is receiving. A red **TX** means it is transmitting. The time at the top right shows the latest sample in UTC. During a transmission, watch the two large meters.

- **Po** shows output as a percentage on the radio’s meter. **«Установка RF POWER»** shows the power control setting. The two readings can differ.
- **КСВ** (SWR) appears during TX when Po is above zero. A dash means no reading. Values above 3.0 appear as “>3,0”.

![IC-7300 meters during a transmission on 80 m](docs/ic7300-meters.png)

The S-meter appears on receive. ALC and compression appear on transmit. The right side shows voltage (Vd) and current (Id). When CAT is slow, AutoCQ temporarily skips the extra meters. **«Последний TX»** (Last TX) keeps the time, frequency and highest sampled Po and SWR from the last transmission.

On receive, **OVF** shows whether the IC-7300 detected receiver overload. A red bar indicates overload. «Нет данных» means no reading is available. AutoCQ logs when overload appears and clears. An OVF indication alone cannot explain a USB dropout.

![The IC-7300 has detected receiver overload](docs/ic7300-meters-ovf.png)

#### BYPASS and TUNER

On receive, the two buttons below the meters correspond to the short and long presses of the radio’s TUNER key. Click either button **once**. There is no need to hold the mouse button down.

- **Включить BYPASS** requests OFF when the IC-7300 reports ON. A fresh ON → OFF reading on the same frequency turns the button turquoise. Its label changes to **Выйти из BYPASS**.
- **Выйти из BYPASS** requests ON when the IC-7300 reports OFF. The button returns to **Включить BYPASS** when the radio reports ON.
- **TUNER · Настроить** starts a matching cycle. The IC-7300 transmits briefly. Choose a clear frequency and make sure the antenna is connected. Leave JTDX’s Tune button alone.

![IC-7300 has switched to OFF](docs/ic7300-meters-bypass.png)

![IC-7300 has switched back to ON](docs/ic7300-meters-tuner.png)

The label on the left shows the **next action**. The text on the right shows the radio’s current reading. An initial OFF leaves the button unlit. If the radio accepts a command but keeps reporting the same state, the panel shows «Нет переключения». AutoCQ never sends a second command on its own. Both buttons are disabled during transmission and while waiting for fresh readings.

![Initial OFF reading](docs/ic7300-meters-off.png)

**TUNER** turns yellow during tuning. If the radio reports tuning after OFF, the panel keeps a yellow notice visible after the cycle ends. The log records the frequency, RX or TX, the command and the radio’s replies.

![Tuning detected after OFF](docs/ic7300-meters-retuned.png)

**External LDG AT-200ProII.** To tune on request, check both settings while receiving.

1. On the LDG, hold **FUNC** and tap **C DN (AUTO)**. The outer LEDs indicate **Semi**, the two middle LEDs in each row indicate **Auto**. To switch modes, press and release **FUNC**, then tap **C DN**. In Semi, high SWR alone will not trigger tuning during transmission. Leaving bypass does not automatically restore Auto. [LDG manual, pages 10, 13 and 16](https://irp.cdn-website.com/4d6cc687/files/uploaded/AT-200ProII_Manual_Rev_D_24.pdf#page=10)
2. On the IC-7300, set **MENU → SET → Function → Tuner → PTT Start** to **OFF** to prevent PTT from starting a tuning cycle after a frequency change. [IC-7300 manual, sections 11 and 12](https://www.icomjapan.com/support/manual/2271/)

The **Bypass** LED lights when the LDG inserts no inductance or capacitance. To tune from bypass, click **«TUNER · Настроить»** once. Skip the separate «Выйти из BYPASS» (Exit bypass) step, which can itself start a tuning transmission. Stop automation, switch off the amplifier and check that the frequency is clear. Avoid testing bypass by transmitting into a known high SWR.

#### After Tune in JTDX

When you end Tune between calls, AutoCQ shows «Проверка приёма» (Checking receive). It waits up to six seconds for JTDX to report PTT Off on the original dial frequency. With an IC-7300, AutoCQ also needs a fresh RX reading from the radio on that frequency. AutoCQ makes no calls during this check.

Once receive is confirmed, AutoCQ continues monitoring your targets, awards or expeditions with the same queue and session end time. A dial change, an alarm, a manual stop or a missing confirmation stops automation. If you were calling CQ or interrupted a QSO, check receive and restart automation manually.

![AutoCQ waiting for receive confirmation after Tune in JTDX](docs/monitor-after-tune.png)

### IC-7300 transmit protection

Protection is on by default when JTDX uses the IC-7300 through OmniRig Rig 1. Keep AutoCQ running. You can close the meter window. Protection covers FT8 and FT4, including calls made manually in JTDX, monitoring, award and expedition searches and sessions started from the website.

**Stop automation and wait for receive before changing the dial frequency.** To start, AutoCQ needs a fresh RX reading and matching dial frequencies on the IC-7300 and in JTDX. It keeps this reference throughout the session, including pauses. You can still change the audio offset on the JTDX waterfall.

At the first mismatch, even 1 Hz, AutoCQ stops automation and sends Halt TX to JTDX. It checks CI-V replies from the radio, JTDX status messages and the JTDX log entries for transmissions and PTT release. Polls normally start about 0.6 seconds apart when the channel is free. CAT delays can increase this interval. Returning to the original frequency does not restart automation.

![The IC-7300 moved to 3.673000 MHz while JTDX still shows 3.573000 MHz](docs/ic7300-frequency-stop.png)

**Tracing a change.** In %LOCALAPPDATA%\JtdxAutoCQ\runtime.log search for «Перестройка» for tuning commands and «Контроль частоты» for the stop reason. For AutoCQ commands, the log records the target, CI-V command, reply and readback. It separately records JTDX band selections, commands visible through OmniRig and observed frequency changes. Some external commands are invisible to AutoCQ. A changed reading alone cannot identify the sender.

To change the limits, stop automation and wait for receive. Open **«Приборы IC-7300» → «Настройки защиты»** (Meters → Protection settings) or **«Журнал и дипломы → IC-7300 · Защита передачи»**. Set your limits and click **«Сохранить»** (Save). Your choices survive restarts.

![Default AutoCQ transmit protection settings](docs/ic7300-protection.png)

- Set **SWR** from 1.1 to 3.0. The first reading at or above the limit triggers a stop. The default is 2.0.
- Set **output Po** from 0 to 99% of the output meter scale. Zero detects a complete loss of output. A setting of 5% detects output of 5% or less. Choose a value below your normal Po reading on that band.
- The **delay** of 1 to 4 seconds applies only to low Po in USB-D or LSB-D. The default is 2 seconds. The timer resets when output recovers, the radio returns to receive or measurements are interrupted.

Clear **«Останавливать TX при высоком КСВ или низкой Po»** for SWR and power warnings only. Frequency checks continue even with USB recovery turned off. USB recovery has its own link check and can stop automation if the radio stops responding.

When a limit is reached, AutoCQ stops automation, sends Halt TX to JTDX and logs the reason. If the IC-7300 is still transmitting on the same frequency, AutoCQ retries the stop and attempts to return the radio to receive over CI-V. Check that the radio has actually stopped transmitting.

While an alarm is active, AutoCQ blocks «TUNER · Настроить» (Tune) and «Выйти из BYPASS» (Leave bypass). Both commands can start a transmission. You can enter bypass once the radio confirms receive. To tune again, resolve the cause of the alarm and click «Сбросить защиту» (Reset protection).

![Start locked after an SWR trip](docs/ic7300-meters-rx.png)

After fixing the problem, open the meters and click **«Сбросить защиту»** (Reset protection). The radio must confirm receive with fresh readings and JTDX must have stopped TX. Wait for setup and recovery to finish. The lock survives a restart. Start automation again manually.

**If RX is visible but reset is unavailable**, read the red banner. If OmniRig takes time to confirm receive after a TX dropout, check TX on the radio itself. AutoCQ keeps checking for up to 110 seconds without resetting USB again or restarting JTDX. It checks twice for receive, matching frequencies, working CAT and an active JTDX audio input.

If the check ends with **«Закройте JTDX»** (Close JTDX), confirm receive, close JTDX and wait for **«1. Подготовить»** (Prepare). Click it and start JTDX as usual. If you use LogHX, leave it open and start JTDX from the logbook. Verify the frequency and reception in JTDX.

![Receive has returned but JTDX needs to reconnect](docs/ic7300-meters-blocked.png)

**If the link fails during TX**, AutoCQ requests a stop and locks out new sessions when protection is enabled. Check the TX/RX light on the IC‑7300 immediately. If it is red, stop transmission manually. With USB disconnected the computer may no longer be able to stop TX. Arrange an independent way to stop transmission before operating remotely.

![Reset remains unavailable until the IC-7300 confirms receive](docs/ic7300-meters-usb.png)

**When readings are late**, AutoCQ checks RX/TX state, frequency and mode first. During TX it also reads Po and, when there is output, SWR. Voltage, current and other details may arrive later. A dash means the reading is unavailable.

The meters go blank after three seconds without a fresh measurement. If the IC‑7300 itself replied over CI‑V within the last second and its frequency and RX/TX state match JTDX, the panel shows **«Повтор опроса» (Retrying)**. Allow up to one more second for readings to arrive. When they return, operation continues without a reset. USB recovery uses the same retry even with SWR and power protection set to warnings only.

![Brief check while waiting for readings](docs/ic7300-meters-retry.png)

Without a fresh radio reply during TX, protection trips after three seconds without measurements. Even repeated replies cannot extend the check beyond four seconds from the last measurement. An explicit CAT fault or detected USB disconnect triggers a stop request immediately. Check the reason in the meters or log and verify TX on the radio itself.

![No fresh IC-7300 readings](docs/ic7300-meters-lost.png)

Polling can miss brief spikes. If USB fails, a stop command may never reach the radio. Keep an independent way to stop TX when operating remotely. The scales use the [Icom CI-V table](https://icomuk.co.uk/files/icom/PDF/advancedManuals/IC-7300_ENG_FM_12.pdf#page=161) and [Hamlib data](https://github.com/Hamlib/Hamlib/blob/master/rigs/icom/ic7300.c).

### Remote control

[IC‑7300 station panel](https://ub3dqy.com/en/account/remote/)

Leave the station PC and power supply on. Connect the IC‑7300 over USB and disconnect the amplifier. Keep LogHX, JTDX and AutoCQ on the station PC. To listen, open [At the radio](https://ub3dqy.com/en/account/remote/audio/station/) on the station PC and enter the separate audio code in the panel's listening section.

1. Select USB‑D and FIL1 with split off. Set CI‑V address 94h, USB Echo Back ON and 115200 baud. Use IC‑7300‑DATA‑FIL1, IC‑7300‑DATA or IC‑7300 on OmniRig Rig 1. Select OmniRig Rig 1 in JTDX. Run all apps at the same Windows privilege level. If you use LogHX, launch JTDX from its LogHX icon.
2. Set your session duration and select CQ or monitoring in AutoCQ. Stop automation and return JTDX to receive. Open My account → More → AutoCQ control on the website. Enter your website password and choose Get code. The code is valid for five minutes. Keep it private.
3. In AutoCQ open «Журнал и дипломы → Удалённое управление». Paste the code and click «Привязать по коду». The account call must match the JTDX call. The password stays on the website. Windows protects the station key under your user account.
4. Select only bands your connected antenna supports. Set an RF POWER limit. This is the control setting in percent. Check actual output with a meter. Confirm the amplifier is disconnected, click «Разрешить до закрытия AutoCQ» and close the settings window.
5. Click Take control on the website. While still at the radio, check CAT, JTDX, frequency and RF POWER. Stop AutoCQ and return to receive before changing bands or power. A band change selects the preset for the current FT8 or FT4 mode. Wait until the JTDX and radio frequencies match.
6. Start AutoCQ authorizes transmission with the settings on the station PC. Pause after QSO lets the exchange finish. STOP requests an immediate halt and releases control. Take control again to restart. The local STOP button also disables remote access.

![Allowed bands and RF POWER limit in AutoCQ](docs/remote-demo.png)

![Web controls](docs/remote-panel.en.png)

Keep the tab visible. If you close it, minimize the browser or lock your phone, AutoCQ sends JTDX a halt request after about 12–15 seconds. If AutoCQ loses contact with the server, its watchdog fires after 8 seconds. Reconnecting never restarts TX. A session started locally is independent of the web link.

The power buttons send CI‑V commands. Loss of CAT alone cannot confirm power off. Power on requires the 13.8 V supply, a working USB connection and OmniRig. Test everything beside the radio first, including link loss. Keep an independent way to stop transmission if Windows or JTDX hangs.

The website holds the latest status including the DX call, frequency and counters. Your QSO log stays local. Optional audio travels directly between browsers. Enable access each time AutoCQ starts. To unlink, click Unlink station on the website and «Забыть привязку» in AutoCQ. Pair again after a password change or 90 days of inactivity.

### Restoring CAT in JTDX

You may see decoded stations while the dial stays frozen and the dot next to it is red. Audio has returned, but JTDX still has no rig control. Leave automation off. Once the IC‑7300 confirms receive mode through OmniRig, AutoCQ invokes Retry in JTDX. This works even if you have never enabled USB recovery.

Open «Журнал и дипломы → IC-7300 · USB и запуск JTDX». The «Связь JTDX с трансивером» panel shows what AutoCQ is waiting for. AutoCQ checks the CAT connection inside JTDX, gets a fresh receive status and compares the JTDX dial with the IC‑7300. If they differ, it shows both readings in hertz.

Start and Resume stay locked on both the PC and the web panel until the checks pass. This applies to every mode, including award and expedition monitoring. Once the connection returns, check the dial and incoming signals. Start your chosen mode when ready.

If all three attempts fail, Start stays locked. During USB recovery, leave JTDX open. AutoCQ can try another series after a pause and a fresh receive confirmation. Otherwise check power, USB and OmniRig Rig 1. On the station PC, click the red dot in JTDX, then Retry. If the error persists, click Show Details.

Close JTDX before installing the update. Then click «1. Подготовить» in AutoCQ and launch JTDX as usual.

### USB recovery and JTDX startup

Open **«Журнал и дипломы → IC-7300 · USB и запуск JTDX»** to see which settings the radio confirmed at startup. The check works without a website account or permission to reset USB.

**Switching from RS‑BA1 to FT8 or FT4**

1. Leave the IC‑7300 on receive. In RS‑BA1, clear **Software closing turns OFF the Radio** under **Option → Connect Setting**. If it is already clear, just close the panel with **File → Exit**. The **Connect** button can turn off the radio.
2. Start LogHX and check that OmniRig Rig 1 sees the IC‑7300. Use USB or USB‑D, turn Split off and tune to a standard FT8 or FT4 dial frequency. If the previous session left the dial **55 Hz high**, you can leave it there. For 20 m FT8, for instance, either **14.074000 MHz** or **14.074055 MHz** will work.
3. Click **«1. Подготовить»** (Prepare). Wait for the log entry starting with «IC-7300. Запомнил…» confirming the saved frequency. Within two minutes, open JTDX from LogHX. Leave the radio on receive and give it a few seconds without moving the dial.
4. AutoCQ checks USB‑D, FIL1 and the 3.2 kHz passband. If the dial is still exactly 55 Hz high after startup, AutoCQ returns it to the standard frequency once. If JTDX has already corrected the dial, AutoCQ skips that command. Check the IC‑7300 window or the AutoCQ log. In this example you should see **14.074000 MHz**.

![Startup results on 20 m. The Pwr setting is an example](docs/ic7300-usb.png)

If you tune to another frequency, transmit or enable Split, AutoCQ cancels the setup. If confirmation is missing, verify the dial, USB‑D and filter on the radio before transmitting. To try again, close JTDX and click «1. Подготовить». The check leaves RF POWER alone and keeps automation off.

**Enable recovery at the station**

1. Disconnect the amplifier. For CI‑V control set **MENU → SET → Function → Time-Out Timer (CI‑V) → 3 min** on the IC‑7300. Have an independent way to stop TX if the computer or USB fails.
2. Windows requires administrator privileges to cycle a port. Right-click LogHX and AutoCQ and choose Run as administrator. Wait for OmniRig to connect. Choose «Подготовить» in AutoCQ and launch JTDX through LogHX. Stay on receive with automation stopped.
3. Click **«Разрешить восстановление USB»** and confirm the conditions. AutoCQ remembers your choice for this radio and USB port. If you upgraded from 0.9.56, which only granted permission for one session, enable recovery once if your choice has yet to be saved.
4. If CAT stops responding, AutoCQ checks several times, stops automation and requests one port reset. After a loss during TX it waits at least 195 seconds unless RX is confirmed. An active TX indication blocks the reset. If TX sticks, use your independent stop immediately.
5. To reconnect manually, take control on the [panel](https://ub3dqy.com/en/account/remote/). Stop AutoCQ and verify RX. After STOP take control again. Choose **USB connection → Reconnect USB**. CAT and audio will drop briefly.

**Recover sooner when you are at the IC‑7300**

If the TX/RX light on the radio is red, stop transmission manually straight away. If you cannot stop it, switch the radio off. JTDX can show receive while the transmitter is still keyed.

1. Check that the powered radio itself shows a green TX/RX light and the amplifier is disabled. Click **«Тревога · проверьте TX»** in the main window.
2. Once AutoCQ starts waiting for USB recovery, click **«Передачу снял вручную — восстановить связь»** at the bottom of the meter window. Confirm that you checked the light in person. Choose No if you are away from the radio or unsure.
3. Confirmation is valid for 20 seconds for this incident only. AutoCQ requests a fresh JTDX status and checks the connection. A new TX indication cancels confirmation. If the checks cannot finish in time, the original protective pause continues. The meter window shows the current step and countdown. Click **«СТОП»** to cancel further attempts.

![Local confirmation at the radio in the meter window](docs/ic7300-meters-recover.png)

The button requires prior USB recovery permission and an alarm for a lost link during TX. Automation and JTDX transmission must be stopped. It stays hidden while the website control panel is enabled or during an RDP session. Never use it through other remote desktop software. When operating remotely, keep the 195-second pause and use an independent way to stop TX.

AutoCQ checks the port more frequently when USB returns. If the message says it is waiting for the desktop to be idle, leave the mouse and keyboard alone for two seconds. Each incident allows one USB reset. A new dropout during another transmission after confirmed recovery and alarm acknowledgement starts a separate check. Investigate repeated dropouts before transmitting again.

**If OmniRig itself freezes**

If OmniRig fails to respond within 12 seconds, AutoCQ stops the session and requests a fresh receive status from JTDX. If you recently transmitted, the IC‑7300 window shows how much time is left before the port can be reset. To cancel a pending reset, click **«СТОП»** in the main window. Your permission stays in effect for future sessions.

![In this example, 128 seconds remain after TX](docs/ic7300-wait.png)

If the stalled request returns but OmniRig still cannot open the port or supply a reliable status, AutoCQ checks again after 4 seconds. Keep LogHX and JTDX open. If the IC‑7300 responds on its own, AutoCQ moves on to checking JTDX without resetting the port.

![OmniRig could not open the port. The post-TX pause has 179 seconds left](docs/ic7300-retry.png)

While the port is busy, AutoCQ keeps checking. If OmniRig reports the radio offline three times in a row, AutoCQ checks the port once more before reconnecting it. Without receive confirmation after TX, AutoCQ waits at least 195 seconds. A reset requires a fresh receive status from JTDX. AutoCQ allows only one automatic USB reset per incident.

If the OmniRig request itself stays frozen, AutoCQ can request the reset after the pause with a fresh JTDX receive status. If the status is missing for another 45 seconds, AutoCQ cancels the reset and continues checking the connection. When there was no recent TX, those 45 seconds start when AutoCQ detects the freeze.

If audio is back but JTDX CAT is still offline during USB recovery, AutoCQ can try another set of three CAT retries at least 30 seconds after the last command. Both the radio and JTDX must provide fresh receive reports. Further CAT attempts do not trigger repeated USB resets or JTDX restarts.

**After reconnecting**, leave automation off. Follow the steps in «IC-7300 · USB и запуск JTDX» or the AutoCQ log. Your saved USB recovery permission covers the following steps.

1. AutoCQ identifies the returning IC‑7300. If OmniRig responds but the radio does not, AutoCQ may apply the current Rig 1 settings once. The OmniRig window may briefly appear. This requires Rig 2 to be disabled and RTS and DTR to be unused for keying.
2. Once the IC‑7300 confirms receive, AutoCQ checks both USB Audio CODEC endpoints and the JTDX recording session. It tries to dismiss a SoundInput error with just an OK button. If repeated checks confirm RX and the audio input stays closed for 4–8 seconds, AutoCQ can close the prepared JTDX normally and restart it once. LogHX stays open. Multiple instances, special launch options or a dialog requiring your input may need attention.
3. Wait for **«USB, OmniRig и звук JTDX работают»**. AutoCQ checks radio receive, JTDX CAT, matching frequencies and active audio input twice. Check for new decodes and verify Pwr. If protection tripped, fix the cause and reset the alarm in the meters. Start automation manually.

![Automation remains off after JTDX restarts](docs/ic7300-recovery.png)

**«СТОП»** cancels the remaining steps. Windows may finish a port reset that has already started. If JTDX has closed, use «1. Подготовить» and start JTDX from LogHX again.

If the connection does not recover, check the radio itself for receive mode. If OmniRig is still unresponsive, close JTDX and LogHX, then reopen LogHX. When the frequency returns, click «1. Подготовить» in AutoCQ and launch JTDX from LogHX. AutoCQ never forces station programs to quit.

**Next time you start AutoCQ**, keep the same precautions and run the programs as administrator. Leave automation off while AutoCQ checks the radio, confirms receive mode and compares the frequency in JTDX and OmniRig. Wait for «Восстановление USB включено по сохранённому разрешению». Recovery is now active. Enable website access separately each time you open AutoCQ.

**To revoke permission**, click **«Выключить восстановление USB»**. This works even when the radio is disconnected. If you move the cable to another port or change radios, turn recovery off and enable it again for the new connection.

The supported IC‑7300 has a CP210x bridge and a USB Audio CODEC on the same internal hub. A different port, unknown device or busy serial port prevents a reset. If Windows loses the device completely or the radio hangs, you may need to reconnect it physically.

**Save the Pwr setting**

With automation stopped, enter a tested level in dB. Tick the checkbox and click **«Сохранить уровень»**. This applies the setting at the next «Подготовить» before JTDX starts. Select the USB Audio CODEC output and disable per-band power memory for TX and Tune in JTDX. Verify the level and ALC locally. The screenshot shows an example. RF POWER is set separately on the radio. Clear the checkbox and save to leave Pwr to JTDX.

### Pause after a QSO

When you need a break, click **«Пауза после QSO»** (Pause after QSO). AutoCQ finishes the current contact or CQ and waits for JTDX to return to receive. The header shows the remaining session time while paused.

Click **«Продолжить»** (Resume) while JTDX is receiving. AutoCQ resumes the same session with its remaining time and queue. It waits for a fresh message if a queued station's decode expired during the pause.

![Remaining time during a pause and the Resume button](docs/pause-qso-demo.png)

## 4. Main settings

| Russian label | Meaning |
| --- | --- |
| Время автомата, мин | Session duration in minutes. An active contact is finished before stopping. |
| Повторов 73 без ответа | How many times to repeat the sign-off if the other station stops replying. |
| Вызовов без ответа | Call attempts allowed without a reply. |
| CQ без ответа до поиска | Unanswered CQs before searching the left pane, when search is enabled. |
| Смена периода без ответа, мин | Time without CQ replies before trying the other TX period. |
| Хранить позывной в очереди, мин | Time before stale queue entries expire. |

**«Поиск станций CQ»** enables searching received CQs after the selected threshold. After an unsuccessful call, AutoCQ returns to CQ: CQ → station → CQ.

Set the call limit and sign-off retries before clicking Prepare, with JTDX closed.

The first call may wait if you enable automation during your own transmit period. If more than 1.5 seconds of the period have elapsed in FT8 or 1 second in FT4, AutoCQ waits for the next opportunity to send a full message. Incoming calls retain priority while you wait.

### When the other station repeats its report

Say you send **-08**, receive **R-11** and reply with **RR73**. AutoCQ checks the next report addressed to you.

- Another **R-11** prompts AutoCQ to send **RR73** again.
- A change to **R-09** prompts AutoCQ to repeat your **-08** once and listen for a reply. If another report comes in, AutoCQ returns to the sign-off. The status line and journal show the change.

The same rule applies after 73 and RRR. AutoCQ compares the signed number in the message. The R prefix and fluctuations in the SNR column alone do not count as changes. If you sent a report with an R prefix, the repeat keeps it. AutoCQ needs a record of your transmitted report from this same contact.

Each new report addressed to you resets the unanswered retry counter. With the setting at 2, the first quiet receive period is followed by up to two extra sign-offs, with a chance to reply after each. A final confirmation completes the exchange.

Once you have sent RR73 or 73, a report to someone else leaves your pending retry and counter in place. AutoCQ waits for the remaining decodes in that period. If there is no reply to you, it repeats the sign-off within your limit. This applies to FT8 and FT4 in both normal operation and monitoring. A manual Halt Tx still stops transmission.

Only sign-offs actually repeated after silence count toward the limit. Repeating your own report does not use a retry. If JTDX skips a transmission or substitutes a different message twice in a row, AutoCQ listens through the last reply period before moving to the next station, calling CQ or returning to receive in monitoring mode.

![DL1AAA changes the report from R-11 to R-09 and AutoCQ prepares to repeat -08](docs/signoff-retry-demo.png)

## 5. The station queue

Incoming callers are queued automatically. Among stations calling in the same period, those not yet worked on the current band and mode come first. DXCC priorities and queue order then apply.

If a station just selected for calling does not reply, but another station calls you in that receive period, AutoCQ answers the caller. An established report exchange is not interrupted.

If a queued caller sends a report to someone else, **«Занят другой связью»** (Busy with another contact) appears beside the callsign. The caller keeps its place. AutoCQ skips the call or cancels the next report if you have already replied. It can answer another caller, call a priority station or send CQ. Monitoring continues without sending CQ.

The station becomes eligible again when it calls you, calls CQ or sends 73, RR73 or RRR to the other operator. If the station goes quiet, AutoCQ waits for two more opportunities to hear it, about a minute in FT8 or 30 seconds in FT4. Each new report to another operator restarts the wait. Your usual queue expiry time still applies.

![W2ABC keeps first place while AutoCQ answers W3ABC](docs/busy-caller-demo.png)

To add a station yourself, enter its callsign below **«Очередь станций»** (Station queue) and click **«Добавить»** (Add). After the current contact and available incoming callers, AutoCQ calls it directly. It does not wait for a CQ or a new decode from that station. This direct call uses JTDX's current TX period and audio frequency.

**«Выше»** and **«Ниже»** move an entry up or down. **«Изменить»** edits the callsign; **«Удалить»** removes it. **«Нет ответа»** means the attempt limit was reached. Select it and click **«Повторить»** to retry. Completing a QSO removes its old queue entry even if logging is delayed.

In **«Станции из левого окна JTDX»** (Stations from the JTDX left pane), select a recent message and click **«Позвать выбранную»** (Call selected). This is the set of messages available to AutoCQ, rather than a complete band log.

## 6. DXCC priorities and exclusions

**«Приоритетные DXCC»** selects preferred entities. Before its own CQ, AutoCQ can call an eligible priority station from the left pane. **«Вызывать приоритетные DXCC после 73, RRR или RR73»** also allows selecting a station after one of those messages.

The **sender** is selected. In “AA1AA JA1BBB 73”, JA1BBB sent the sign-off and becomes the candidate. The message must be fresh and available through JTDX's display filter.

Suppose W4ABC sends “W7ABC W4ABC RR73” and “W9XYZ W4ABC -12” in the same period. W4ABC is already working the next station. AutoCQ skips W4ABC in priority selection and monitoring, even if only RR73 appears in the left pane and the report is available in ALL.TXT. A fresh CQ or sign-off in a later period makes W4ABC eligible again.

![W4ABC is busy and AutoCQ calls W5ABC](docs/busy-target-demo.png)

**«Исключения DXCC»** selects entities to skip. Exclusions apply to priorities, the manual queue and monitoring. Check this list if an otherwise matching station is not called.

### Priority and monitoring profiles

Stop automatic operation. **«Приоритетные DXCC»** (DXCC priorities) and **«Цели мониторинга»** (Monitoring targets) have separate profiles. You can name both sets “40 m evening” and switch them independently. Select the radio band yourself.

In **«Приоритетные DXCC»**, check the entities, type a name in the top field and click **«Сохранить профиль»** (Save profile). This saves all checked entities, including those hidden by the search filter. To create another set, change the selection and enter a different name.

![A South America priority profile with Brazil and Chile selected](docs/priority-profiles.png)

In **«Цели мониторинга»**, a profile includes DXCC entities, exact callsigns, patterns, slash suffixes and **«Одна связь на цель на диапазоне»** (one contact per target per band). Click **«Добавить приоритетные DXCC»** to add missing entities from the current priority list. The line under the list shows how many are new and how many exclusions were skipped. All existing targets and priorities stay in place. If you change priorities later, click again to add any new entities.

![The 40 m evening profile with /P and /MM checked and /3 in the Other field](docs/monitor-priorities.png)

To switch sets, choose a name, click **«Загрузить»** (Load), review the selection and click **«Применить»** (Apply). The timer, operating mode and DXCC exclusions stay the same. **«Отмена»** (Cancel) keeps the current settings.

AutoCQ saves profiles immediately on this computer and keeps them after a restart. It asks for confirmation before replacing or deleting a profile. **«Удалить»** (Delete) removes only the saved profile. Cancel leaves saved changes and deletions in effect.

## 7. Monitoring wanted stations

Open **«Цели мониторинга»** (Monitoring targets). Select DXCC entities, exact callsigns, patterns or slash suffixes. Matching any one selected target is enough.

![With /P and /MM selected, AutoCQ skips W2ABC/M, calls W3ABC/MM and lists DL1AAA/P as another target](docs/monitor-demo.png)

Separate callsigns with spaces, commas or new lines. In patterns, ***** matches any number of characters and **?** matches one: `9J*` matches calls beginning with 9J; `K?ABC` matches K1ABC or K2ABC.

Click «Применить» (Apply), enable **«Режим мониторинга»**, then click **«2. Включить мониторинг»**. AutoCQ listens for recent CQ, 73, RRR and RR73 from matching stations. A sign-off selects its sender. After the QSO or attempt limit, the program returns to receive. It does not call CQ in this mode.

If the other station sends 73, RRR or RR73 before reports are exchanged, the call limit still applies. AutoCQ resumes monitoring once the attempts are used up.

### Callsigns with slash suffixes

1. Stop automation and open **«Цели мониторинга» → «Станции с дробью»** (Monitoring targets → Slash suffixes). Check any of `/P`, `/M`, `/MM`, `/AM`, `/QRP`, `/R`, `/A` and `/LH`.
2. Add other endings in **«Другие»** (Other), separated by spaces or commas, for example `/3 /QRPP`. AutoCQ treats `mm` and `/MM` as the same suffix and removes duplicates.
3. To look only for portable and maritime mobile stations, check just `/P` and `/MM`, clear the other targets and click **«Применить»** (Apply). Enable **«Режим мониторинга» → «2. Включить мониторинг»**. Any DXCC entities, callsigns or patterns you keep will also qualify as targets.

AutoCQ checks the end of the sender’s full callsign decoded by JTDX. The `/MM` box matches `W3ABC/MM`. It skips `W3ABC/M` and `MM/W3ABC`. Incoming callers still have priority. DXCC exclusions apply when the entity is known.

With **«Одна связь на цель на диапазоне»** (one contact per target per band) checked, working `DL1AAA/P` on 20 m still leaves other `/P` stations on 20 m eligible. The pattern `*/P` remains a single shared target. Profiles save your suffixes. In **«Дежурный приём»** (Listening watch), select **«Использовать заданные цели мониторинга»** to use them for alerts.

### When a station calls you

AutoCQ answers stations calling you when running CQ, monitoring or searching for award contacts. A station on your DXCC exclusion list is marked as excluded in the queue. Other callers get a reply ahead of the next CQ or outgoing call.

![AutoCQ answers a repeat call from DL1AAA and marks JA2AAA as excluded](docs/monitor-callers-demo.png)

If you are busy, callers wait in the queue until your current QSO finishes. Say you send 73 and someone calls you in the following receive slot. AutoCQ answers that station first, even if it hears an award target in the same slot. If the station you have called has yet to answer, AutoCQ can switch to an incoming caller once the receive slot is complete.

When several stations call in the same slot, AutoCQ gives priority to stations you still need on that band and mode. It also uses your DXCC priorities and queue order. A fresh call from a station you have worked can enter the AutoCQ queue with JTDX's «Отв. B4» (Answer B4) enabled or disabled.

The one-contact-per-target limit and five-minute pause after reaching the unanswered call limit apply to target selection. They do not prevent answering an incoming caller. After the QSO or attempt limit, AutoCQ checks other callers and resumes monitoring with the same targets and time remaining. It does not call CQ in this mode.

At the session deadline, AutoCQ finishes the current QSO and handles available incoming calls received before time ran out. New targets and new calls after expiry do not extend the session. Entries marked «Нет ответа» (No answer) are skipped.

If a station sends an acknowledged report late, AutoCQ can resume the exchange after the current contact. For five minutes, JTDX keeps the time of the first report in that attempt and the last report sent to that station. It uses those details when logging the contact automatically.

### Calling another station manually

While monitoring is listening, you can double-click an interesting station's message in JTDX's left pane, even if that station is outside your targets. AutoCQ accepts your choice and follows the contact. Keep JTDX's AutoTX and AutoSelect enabled.

You can also open **«Станции из левого окна JTDX»** in AutoCQ, select a row and click **«Позвать выбранную»** (Call selected). Recent CQ, 73, RRR or RR73 messages are supported. If a contact is already in progress, the button saves your selection until it ends. The selected message must still be available when the call starts.

![Calling DL1AAA manually while keeping the monitoring targets](docs/monitor-manual-demo.png)

After the QSO or the configured number of unanswered calls, AutoCQ returns to receive and resumes your original targets. Monitoring stays enabled, and its settings and time remaining are preserved. The activity log identifies the manual selection.

This permits one contact attempt even for a non-target station, an already completed target or a station in a retry pause. DXCC exclusions still apply. Once the session timer expires, the module will not start new manual calls; the current contact finishes as usual.

### One contact per target per band

**«Одна связь на цель на диапазоне»** applies to the **target**, rather than to every individual station. With Japan selected, any completed Japanese contact on 20 m completes the Japan target on 20 m. Other Japanese stations on that band are then skipped; Japan on 40 m can still be available.

An exact callsign target is checked for that callsign. A pattern target is completed by a matching contact. AutoCQ uses the main logbook, including earlier sessions and contacts made in other programs. Clear the checkbox to work several stations from the same entity on the same band.

### Stations that did not answer

**«Пауза мониторинга»** (Monitoring retry pause) lists stations that reached the **«Вызовов без ответа»** (Unanswered calls) limit. For example, with a limit of 2 the five-minute pause starts after two transmissions and the last receive period without a reply. If JTDX ends the attempt early, AutoCQ waits for a new message. A replay of the original line cannot start another call.

If a station answers another operator, AutoCQ skips the repeat and continues searching. Even on the last allowed attempt, the station stays off the five-minute pause list. A fresh CQ or RR73 from that station in the left pane makes it eligible again. Incoming callers still have priority.

When JTDX ends a call after a missed decode, the callsign may remain in the DX field. AutoCQ blocks an automatic repeat for that callsign and keeps monitoring. If JTDX turns Enable Tx back on, AutoCQ checks for a manual selection. Without one, it cancels the repeat, waits for confirmation of receive mode and checks fresh messages.

In this example, W4ABC missed both calls and is on pause. The call to W5ABC ended after the first attempt. When W5ABC sent a new RR73, AutoCQ selected W5ABC again.

![W4ABC is on pause while AutoCQ calls W5ABC again on a fresh RR73](docs/monitor-timeouts-demo.png)

Each row shows the remaining time and the local time when the pause ends. After five minutes the row disappears. Another call requires a fresh message. Use «Снять отметку попытки» in the left-pane tab to retry sooner. Stopping monitoring clears the list.

Stopping monitoring, including a timer stop, clears this list and its pauses. Clearing the monitoring-mode checkbox also resets them. Other entries and completed contacts are preserved.

## Expeditions and rare stations

1. Open **«Журнал и дипломы → Экспедиции и редкие станции»** (Logbook and awards → Expeditions and rare stations). You can browse spots and announcements right away.
2. Tick the targets you want. **«Редкие DXCC»** (Rare DXCC) includes entries up to the selected Most Wanted rank. Use **«Мои DXCC…»** (My DXCC) to pick personal targets. Their band selector sits next to that button.
3. With JTDX connected and receiving, click **«Начать поиск»** (Start search). AutoCQ uses the session time set in its main window.

![Expedition and rare-station search with demo data](docs/expeditions-demo.png)

The **«Активность»** (Activity) column distinguishes an announcement, a recent spot, and a decode from your JTDX. For an automatic call, AutoCQ waits for a suitable fresh decode on the current band in FT8 or FT4. Incoming calls have priority, and the DXCC exclusion list applies to station selection.

Use **«Диапазон списка»** (List band) to browse 20 m, 40 m, or another band even during a search. The table shows spots and announcements for that band while the search continues on the band selected in JTDX. **«Все диапазоны»** (All bands) includes announcements with no published band.

Select a station on another band to see its frequency and mode. After the current contact, stop the search, change bands in JTDX, and click **«Начать поиск»** again. If you close the search window, you can stop the active session from the main window with **«СТОП»** (Stop).

To include your own clusters, open **«Окна → DX-кластеры»** (Windows → DX clusters) in LogHX and connect to your servers as usual. In AutoCQ, tick **«Кластеры LogHX»** (LogHX clusters). The search uses recent FT8 and FT4 spots received by LogHX.

**«Без свежих спотов FT8/FT4»** means the source has no recent FT8 or FT4 spots. LogHX may be receiving CW or SSB spots, for example. If a source shows **«Недоступно»** (Unavailable), the reason appears next to its name. Hover over the status to see the full line. **«Обновить споты»** (Refresh spots) requests fresh data within the polling intervals.

If WWFF Spotline does not respond, AutoCQ uses Spothole on S50CLX to fetch recent FT8 and FT4 spots with WWFF references. The status above the table and the **Source** column show **«WWFF через Spothole»** (WWFF via Spothole). AutoCQ checks Spotline again on the next refresh. [Spothole](https://s50clx.si/)

DX cluster comments can also identify an activation by a park reference marked POTA or a WWFF reference such as DLFF-0123. These spots keep the search going when the main feeds are unavailable. The last column shows where each spot came from.

Rows marked **DXSPOT** show recent FT8 and FT4 spots. **DXSPOT · календарь** (DXSPOT calendar) shows announcements from operators, including RDA, WWFF, RAFA, IOTA, POTA, and SOTA. Tick the targets you want to find. For RAFA and IOTA, choose **«DX-выезды и экспедиции»** (DX trips and expeditions). When CQDX has no Club Log rank for a station, AutoCQ uses the rank from a fresh DXSPOT spot. [DXSPOT live spots](https://dxspot.ru/) · [Calendar](https://dxspot.ru/expeditions)

NG3K and 425 DX News supply announcements. DX Summit and CQDX supply general DX spots. CQDX also provides Club Log Most Wanted rankings and SOTA activations. POTA, WWFF, WWBOTA, and the RDA cluster add field activations. Wanted RDA identifies rare Russian districts. Source status appears above the table. [NG3K](https://www.ng3k.com/Misc/adxoplain.html) · [425 DX News](https://www.425dxn.org/index.php?op=wcal) · [DX Summit](https://www.dxsummit.fi/) · [Club Log](https://clublog.org/mostwanted.php) · [CQDX](https://cqdx.io/api/docs) · [POTA](https://pota.app/) · [WWFF](https://spots.wwff.co/info) · [WWBOTA](https://wwbota.net/cluster/) · [RDA cluster](https://rdaward.ru/?p=cluster) · [Wanted RDA](https://rdaward.ru/?p=rda_wtd)

## Listening watch

Open **«Журнал и дипломы → Дежурный приём»** (Logbook and awards → Listening watch). Choose your monitoring targets, selected expeditions, or locator prefixes. Separate locators with spaces or commas, for example `KO`, `KO85`, and `KO85AA`. Connected JTDX supplies decodes from the current band. If you select expeditions, AutoCQ also checks their spot feeds.

Enable **«Уведомления Windows»** (Windows notifications) or **«Звук при новой цели»** (Play a sound for new matches) if you want an alert. Click **«Начать приём»** (Start listening). Matching stations appear with the reason they matched. The watch pauses during an AutoCQ session or while JTDX has TX enabled. Closing the window leaves the watch running. Click **«Остановить приём»** (Stop listening) to end it.

![JTDX decodes and expedition spots in the listening watch](docs/listening-demo.png)

## Where am I heard?

With JTDX connected, open **«Журнал и дипломы → Где меня слышат»** (Logbook and awards → Where am I heard?) and click **«Загрузить»** (Load). AutoCQ requests FT8 and FT4 reception reports from the past hour using your callsign from JTDX. The table shows the receiving station, grid, DXCC entity, band and SNR when available. Choose a band to filter the table. The status above it shows when another request is available. [PSK Reporter](https://pskreporter.info/pskmap.html)

![FT8 and FT4 reception reports across several bands](docs/propagation-demo.png)

## JTDX decoding

Open **«Журнал и дипломы → Декодирование JTDX»** (Logbook and awards → JTDX decoding). Choose FT8 or FT4. The window shows measurements from the last five minutes, including decode duration, time from the TX boundary and lost audio blocks. A positive value in **«От границы TX, мс»** means decoding finished after that boundary. A negative value means it finished earlier.

To compare two JTDX settings, let the receiver run and click **«Зафиксировать замер»** (Save a baseline). Change the setting in JTDX. After a few periods, compare your baseline with **«Сейчас»** (Now). Run each setup for five minutes to compare two full windows.

![Decode timings, offsets from the TX boundary, and lost audio blocks](docs/decode-diagnostics-demo.png)

## Review a session

Open **«Журнал и дипломы → Разбор сеанса»** (Logbook and awards → Review a session). The timeline shows AutoCQ commands and decisions alongside JTDX log lines in UTC. Enter an exact callsign to narrow the view to that station. Turn on **«Показывать декоды»** (Show decodes) to see received messages. **«Текущий сеанс»** (Current session) refreshes the view from memory.

AutoCQ keeps up to 20 minutes of the latest session events in memory. Use **«Сохранить XML…»** (Save XML) to keep that segment or **«Открыть XML…»** (Open XML) to review a saved trace. The file contains callsigns and message text.

To compare settings for CQ or ordinary station monitoring, choose **«Настройки из записи»** (Recorded settings) or a saved profile and click **«Прогнать запись»** (Replay trace). AutoCQ compares commands offline and shows the first difference it finds. You can also use the timeline and filters to review award and expedition sessions.

![A session timeline with AutoCQ commands and JTDX transmissions](docs/session-trace-demo.png)

### Stop timing

If contact with the IC-7300 is lost during transmission, check TX on the radio immediately. If transmission continues, stop it manually. Review the timeline afterwards.

1. Open **«Журнал и дипломы → Разбор сеанса»** (Review a session) and check **«Задержки и остановки»** (Delays and stops). The filter covers the entire session regardless of the callsign entered.
2. Select a row to read the details below the list. The left column shows when AutoCQ recorded the event in UTC.
3. Click **«Текущий сеанс»** (Current session) to refresh the readings. AutoCQ tracks the response for up to 30 seconds. When there are retries, measurements start with the first command. Click **«Сохранить XML…»** (Save XML) before starting a new session to keep the record.

| Entry | Meaning |
|---|---|
| IC-7300 · без замера | Time without fresh readings, the delayed polling stage and the active check. With USB recovery enabled, the link check can stop automation even in warning-only mode for SWR and Po. |
| IC-7300 · задержка опроса | Time spent polling and waiting for the AutoCQ window to process the result. If readings go stale after a QSO, the log also shows how recently JTDX logged it. Timing alone cannot establish the cause. |
| HaltTX · JTDX UDP | Time from sending the command to the JTDX log timestamp for handling it, followed by the extra time until AutoCQ read the line. |
| HaltTX · JTDX PTT Off | Time from sending the command until JTDX logged PTT Off. |
| HaltTX · IC-7300 подтвердил RX | Time until a complete reading confirmed receive on the radio. Only polls started after the command count. |

A missing event leaves that part of the sequence unknown. In particular, PTT Off in JTDX cannot guarantee the radio has switched to receive. Search %LOCALAPPDATA%\JtdxAutoCQ\runtime.log for «без замера», «задержка опроса» and «HaltTX» to find the same measurements.

![OmniRig polling stage and JTDX and IC-7300 response times after a stop](docs/stop-timing-demo.png)

## Main logbook and profiles

**«Журнал и дипломы»** (Logbook and awards) sits next to the station list. Open **«Основной журнал»** (Main logbook) to see which history AutoCQ uses. When AutoCQ can identify the open LogHX logbook, it offers that file automatically. If the source is JTDX and the complete history lives elsewhere, click **«Выбрать файл»** (Choose file) and select your LogHX logbook (.lhx2) or an ADIF export (.adi, .adif). AutoCQ reads a copy of the LogHX database while the logger stays open.

![Choosing the main logbook](docs/logbook-source-demo.png)

Open **«Подбор целей DXCC»** (Find DXCC targets) and select a band. AutoCQ shows entities with no contact on that band in the selected logbook. It includes contacts in every mode. Tick the entities you want and click **«Добавить в цели»** (Add to targets). You can see the full list in the monitoring settings.

![Finding entities to work on a band](docs/dxcc-targets-demo.png)

In **«Профили настроек»** (Settings profiles), enter a name such as “40 m in the evening” and click **«Сохранить текущие»** (Save current settings). To use those settings again, stop automation, select the profile and click **«Применить»** (Apply). If the profile changes the sign-off retries or unanswered-call limit, close JTDX, click **«1. Подготовить»** (Prepare) again and restart JTDX as usual.

![Two saved settings profiles](docs/profiles-demo.png)

Select a callsign in **«Станции из левого окна JTDX»** and click **«Почему пропущена?»** (Why was this station skipped?). You can see when a retry pause ends, whether a DXCC exclusion applies, whether the target was completed or whether a fresh message is needed.

![Why a station was skipped](docs/station-reason-demo.png)

**«Итоги сеанса»** (Session results) shows JTDX log entries, final confirmations and the reason for stopping. AutoCQ checks the main logbook by callsign, band, mode and time. With an ADIF export, refresh the export file before checking recent contacts.

![Session results compared with the LogHX logbook](docs/session-summary-demo.png)

### Export contacts to LogHX

If the session results show a JTDX contact that is missing from the main logbook, choose your LogHX `.lhx2` file under **«Основной журнал»** (Main logbook) and open **«Итоги сеанса → Экспорт для LogHX…»** (Session results → Export for LogHX). AutoCQ offers only JTDX ADIF records it can match to logged contacts in that session.

Tick the contacts you want and click **«Сохранить ADIF…»** (Save ADIF). Before saving, AutoCQ checks both logs again and drops any contact that has since appeared in LogHX. Import the resulting ADIF file into LogHX.

![Preview of JTDX contacts to import into LogHX](docs/log-recovery-demo.png)

### Search for HAMLOG award contacts

1. Open **«Журнал и дипломы → Дипломы HAMLOG»** (Logbook and awards → HAMLOG awards) and click **«Обновить каталог»** (Update catalog). AutoCQ downloads the award list, then the published conditions. You can select awards as their search rules become ready. After updating AutoCQ, use **«Разобрать скачанное»** (Process downloaded rules) to process documents already on your computer.
2. Click **«Полученные из кабинета…»** (Received awards from my account) to exclude awards you've already received. Sign in to HAMLOG in your browser, open **My received awards**, and use **Ctrl+S** to save the page as **Webpage, HTML only**. If the list spans several pages, save each one and select all the files in AutoCQ. The **«Полученные»** (Received) filter shows the awards you imported. Their checkboxes are disabled. [My awards on HAMLOG](https://hamlog.online/account/awards.php)
3. Select **«Состояние → Доступны для поиска»** (Status → Available for search), tick the awards you want and close the window. While JTDX is receiving, choose **«Журнал и дипломы → Мониторинг дипломов»** (Logbook and awards → Award monitoring). AutoCQ listens on the current band and calls stations that fit.

![Choosing awards to monitor in AutoCQ](docs/awards-demo.png)

![Importing received awards from your HAMLOG account](docs/hamlog-account-demo.png)

The search depends on the award. A nationwide RDA award looks for stations in European Russia, Asiatic Russia and Kaliningrad. A regional award looks for callsigns from that region. For **Digital QSO Long Distance**, AutoCQ compares your JTDX grid locator with the station's locator from a recent decode. Incoming callers can still get a reply, subject to your DXCC exclusions.

Upload your contacts to your HAMLOG account. There you can see which contacts counted, how many points you have and which awards you can receive. After HAMLOG issues new awards, import **My received awards** again.

Double-click an award to open **«Правила поиска»** (Search rules). Here you can see and edit the criteria. Click **«Сохранить»** (Save) to keep your changes or **«Вернуть исходные»** (Restore original rules) to restore the published settings. AutoCQ keeps your changes when the catalog is updated and lists the awards with saved edits.

![Viewing and editing award search rules](docs/hamlog-plan-demo.png)

If you cannot select an award, click its name to see why. The award may have ended, its conditions may be unavailable, or AutoCQ may not yet have search rules for it. Choose **«Положение HAMLOG…»** (Published conditions) in the row menu to read the original. Use **«Задать свой список целей…»** (Set your own targets) to enter known callsigns, DXCC entities or patterns.

If the download stops, click **«Продолжить загрузку»** (Resume download). AutoCQ will reuse its saved documents and fetch the ones it still needs. The AutoCQ log shows the reason for the interruption.

## 8. Updates

![Updates window](docs/updates-demo.png)

At startup and daily while open, AutoCQ checks GitHub for releases. A newer version highlights Updates and shows a notification. You can disable automatic checks in the window. Requests use public project files; no callsign, settings or log data are uploaded.

Click **«Проверить обновления»** (Check), then **«Скачать»** (Download). Both can run during radio operation. To install, finish the contact and close JTDX. Click **«Обновить и перезапустить»** (Update and restart). AutoCQ checks the archive, updates its files and the JTDX integration when needed, then reopens. Approve Windows permission if requested. LogHX can stay open. After preparation, launch JTDX from LogHX.

Settings and queue entries are preserved. If replacement fails, the installer attempts to restore previous files and keeps a backup beside the downloaded update.

Versions before 0.9.6 have no Updates button. For this first upgrade, close JTDX and AutoCQ and extract the new ZIP over the old folder, replacing files. Open the new application. Future releases can be installed from Updates.

### Following download progress

After clicking Download, the window first shows preparation and connection status. Once the file starts arriving, the bar fills and the window shows the percentage, received and total size, speed, estimated time remaining and elapsed time.

![Demonstration of download percentage, size and time](docs/updates-download-demo.png)

The estimate uses the current average speed and can change. If data stops arriving, the window reports that it is waiting for the server. When the total size is unknown, it shows received bytes and elapsed time without inventing a percentage.

100% means the entire file has arrived. AutoCQ then separately verifies the archive and prepares the update files. Installation becomes available only after validation succeeds. A broken connection or validation failure leaves installation disabled; you can retry downloading.

## 9. Common questions

**No frequency appears, or automation cannot start.** Close JTDX, click Prepare and restart the same JTDX through LogHX. Wait up to 15 seconds. If the build is rejected, check that it is 32A-rc10 Win64.

**A wanted station is visible but is not called.** Check the DXCC entity, callsign, pattern or slash suffix, exclusions and “One contact per target per band”. Monitoring accepts CQ, 73, RRR and RR73. Reaching the unanswered call limit starts a five-minute pause for that station. To retry earlier, select it in the left-pane tab and click «Снять отметку попытки» (Clear attempt). A new target waits while another QSO is active.

**Time has expired but settings are still disabled.** “Finishing QSO / queue” means the session has not ended yet. Use Halt TX for immediate stopping.

**AutoCQ is off but shows JTDX transmitting.** Check JTDX's own AutoTX and AutoSelect; AutoCQ also displays native or manual activity. Use JTDX's Halt Tx to stop immediately.

**GitHub cannot be reached.** Update checks do not control radio operation. Try later or download the release manually.

To use JTDX without AutoCQ, close JTDX and click **«Восстановить прежние настройки JTDX»**. This restores connection settings and counters; the executable integration remains. Advanced removal is described below.

## 10. Author and feedback

AutoCQ is developed by amateur radio operator **UB3DQY**. Click **UB3DQY** at the top of the main window to open **«О программе»** (About) for version information and project links. You can also open it from the AutoCQ tray icon's menu beside the Windows clock.

![About AutoCQ: version, author UB3DQY and website](docs/about-demo.png)

The **«UB3DQY · ub3dqy.com»** link at the bottom of the main window opens the [author's website](https://ub3dqy.com/). About also links to the [project description](https://ub3dqy.com/ru/read/5/) and source code on GitHub.

### Sending a bug report

1. Click **«Сообщить об ошибке»** (Report a bug) at the bottom of the main window as soon as you notice the problem. AutoCQ freezes the preceding 20 minutes. You can do this while it is working.
2. Give the report a short title and explain what happened and what you expected. **«Посмотреть диагностику»** (Preview diagnostics) shows the AutoCQ and JTDX events, program versions and queue state. Events may include callsigns, times and frequencies.

Choose one of the buttons at the bottom of the window.

- **«Отправить в поддержку»** (Send to support). Your description and diagnostics go to the private staff area at ub3dqy.com. No sign-up is required. Wait for the report number. You can copy it from the window.
- **«Отправить и открыть GitHub»** (Send and open GitHub). The diagnostics go to the same private area, and your browser opens an issue draft with your description and report number. Sign in to GitHub to review and publish it.

![Example of a filled-in bug report](docs/bug-report-demo.png)

If the site connection drops, retry in the same window to use the original snapshot. For a long GitHub description, AutoCQ copies the text and report number for you to paste into the draft with **Ctrl+V**.

[Create an issue manually or suggest a feature](https://github.com/ub3dqy/jtdx-autocq/issues/new/choose) · [Questions and discussions](https://github.com/ub3dqy/jtdx-autocq/discussions) · [Project article](https://ub3dqy.com/ru/read/5/)

## Advanced: restore the original JTDX executable

With JTDX closed, run from the AutoCQ folder:

```powershell
.\JTDX-AutoCQ-Patch.exe --jtdx "C:\JTDX64\160-32A-rc10\bin\jtdx.exe" --restore
```

Use your own installed path. The tool verifies `jtdx.exe.autocq-original` before restoring the original. Ordinary preparation and updates do not require this command.
