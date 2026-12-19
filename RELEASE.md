# AutoCQ 0.9.60

## Русский

Если на IC‑7300 с прошлого сеанса осталось 14,074055 МГц, больше не нужно вручную возвращать 14,074000 МГц перед запуском JTDX. AutoCQ теперь распознаёт сдвиг **+55 Гц** и при подготовке, и при запуске. Если JTDX сам вернёт частоту, второй команды не будет. Коррекция работает на стандартных частотах FT8 и FT4. Другие смещения и RF POWER остаются без изменений.

Закройте JTDX перед обновлением. Оставьте IC‑7300 на приёме в USB или USB‑D с выключенным Split. Нажмите **«1. Подготовить»**, дождитесь сообщения о запомненной частоте и запустите JTDX через LogHX. Результат появится в окне IC‑7300 и в журнале. [Пошаговая инструкция](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.md#восстановление-usb-и-запуск-jtdx)

## English

If the last session left your IC‑7300 at 14.074055 MHz, you can now start JTDX without first tuning back to 14.074000 MHz. AutoCQ recognizes a **+55 Hz** offset both during setup and at startup. If JTDX corrects the dial itself, AutoCQ skips the extra command. This works on standard FT8 and FT4 dial frequencies. Other offsets and RF POWER stay unchanged.

Close JTDX before updating. Leave the IC‑7300 on receive in USB or USB‑D with Split off. Click **«1. Подготовить»** (Prepare), wait for confirmation of the saved frequency and open JTDX from LogHX. The IC‑7300 window and the log show the result. [Step-by-step guide](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.en.md#usb-recovery-and-jtdx-startup)
