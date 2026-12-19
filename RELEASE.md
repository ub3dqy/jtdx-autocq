# AutoCQ 0.9.66

## Русский

Исправлено восстановление связи с IC‑7300 после зависания OmniRig. Раньше первый же неудачный опрос после зависания мог прервать восстановление.

- Если порт занят или ответ OmniRig не получен, AutoCQ повторит проверку через 4 секунды. В окне **«Журнал и дипломы → IC-7300 · USB и запуск JTDX»** видны причина ожидания и время до конца паузы после TX.
- Если связь вернулась сама, AutoCQ проверит приём, частоту, CAT и звук в JTDX без сброса USB. Если во время восстановления CAT всё ещё недоступен, программа сможет повторить серию попыток после паузы и нового подтверждения приёма.
- На один сбой остаётся не более одного автоматического сброса USB и одного штатного перезапуска JTDX. Кнопка **«СТОП»** отменяет следующие попытки. Автомат остаётся выключенным.

**При потере связи во время передачи сразу проверьте TX на самом IC‑7300.** Без связи команда остановки может не дойти до аппарата. При необходимости остановите передачу вручную. После восстановления приёма и устранения причины сбросьте тревогу в «Приборах».

Перед обновлением остановите автомат и закройте JTDX. Разрешение USB сохранится. [Подробнее о восстановлении](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.md#восстановление-usb-и-запуск-jtdx)

## English

Fixed IC-7300 recovery after OmniRig freezes. Previously a single unsuccessful check after a hang could end recovery.

- If the port is busy or OmniRig does not return a reliable status, AutoCQ checks again after 4 seconds. Open **«Журнал и дипломы → IC-7300 · USB и запуск JTDX»** to see why it is waiting and how much of the post-TX pause remains.
- If the radio responds on its own, AutoCQ verifies receive, frequency, JTDX CAT and audio without a USB reset. During recovery, additional CAT retries are possible after a pause and fresh receive confirmation.
- Each incident permits at most one automatic USB reset and one normal JTDX restart. Click **«СТОП»** to cancel further attempts. Automation stays off.

**If the link drops during TX, check the IC‑7300 immediately.** The stop request may never reach the radio. Stop transmission manually if necessary. After restoring receive and fixing the cause, reset the alarm in the meter window.

Stop automation and close JTDX before updating. Saved USB permission remains in effect. [Recovery guide](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.en.md#usb-recovery-and-jtdx-startup)
