# AutoCQ 0.9.65

## Русский

**Если во время передачи пропал USB, сразу проверьте TX на IC‑7300.** Команда остановки может не дойти до трансивера. Если он продолжает передавать, снимите TX вручную. Для удалённой работы нужен независимый способ остановить передачу.

- При включённой защите обрыв связи во время TX вызывает отдельную тревогу. AutoCQ выключает автомат, запрашивает остановку в JTDX и сохраняет блокировку после перезапуска. Для сброса нужен свежий ответ самого трансивера на приёме.
- Если разрешено восстановление USB, AutoCQ проверит прежний порт и при необходимости повторно применит настройки OmniRig. Если JTDX не откроет вход USB Audio CODEC, AutoCQ попробует один раз штатно перезапустить подготовленный JTDX на приёме. LogHX останется открытым.
- Ход восстановления виден в окне «IC-7300 · USB и запуск JTDX». AutoCQ дважды проверяет приём, частоту, CAT и звук. Автомат остаётся выключенным. В «Приборах» и журнале появилась отметка OVF при перегрузке приёмника.

Перед обновлением остановите автомат и закройте JTDX. Сохранённое разрешение USB продолжит действовать. [Как проверить станцию и восстановить связь](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.md#восстановление-usb-и-запуск-jtdx)

## English

**If USB drops during transmission, check TX on the IC-7300 immediately.** The stop request may never reach the radio. Stop TX manually if it continues. Arrange an independent way to stop transmission before operating remotely.

- With protection enabled, loss of contact during TX raises an alarm. AutoCQ stops automation, requests Halt TX in JTDX and retains the start lock across restarts. Reset requires a fresh receive confirmation from the radio.
- With USB recovery enabled, AutoCQ checks the saved port and can reapply OmniRig settings. If JTDX fails to reopen the USB Audio CODEC input, AutoCQ can close the prepared JTDX normally and restart it once on receive. LogHX stays open.
- Follow recovery under «IC-7300 · USB и запуск JTDX». AutoCQ checks receive, frequency, CAT and audio twice. Automation stays off. The meters and log now show receiver overload (OVF).

Stop automation and close JTDX before updating. Saved USB recovery permission remains in effect. [Recovery and station checks](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.en.md#usb-recovery-and-jtdx-startup)
