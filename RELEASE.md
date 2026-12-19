# AutoCQ 0.9.67

## Русский

В «Приборах IC‑7300» видны этап восстановления связи и время до следующей проверки. Если связь пропала во время передачи, сразу посмотрите на индикатор TX/RX самого трансивера. При необходимости снимите передачу вручную.

- **У трансивера.** Если усилитель отключён и вы лично видите зелёный TX/RX, нажмите **«Передачу снял вручную — восстановить связь»** и подтвердите приём. В течение 20 секунд AutoCQ запросит свежий статус JTDX и проверит, можно ли начать восстановление раньше.
- **Вдали от станции.** Не пользуйтесь этой кнопкой через удалённый рабочий стол. Если приём не подтверждён, сохраняется защитная пауза 195 секунд. Заранее предусмотрите независимый способ остановить TX.
- AutoCQ быстрее обнаруживает вернувшийся USB, открывает порт OmniRig и проверяет звук JTDX. Если программа ждёт паузы в работе за компьютером, не трогайте мышь и клавиатуру две секунды.
- Исправлено ожидание после повторной потери связи при новой передаче. На каждую отдельную аварию по-прежнему приходится не более одного автоматического переподключения USB и одного штатного перезапуска JTDX.

После восстановления автомат останется выключенным. Кнопка ускоренного восстановления не сбрасывает тревогу. Перед следующей передачей выясните причину сбоя.

Для обновления остановите автомат и закройте JTDX. Разрешение USB сохранится. [Инструкция](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.md#восстановление-usb-и-запуск-jtdx)

## English

The IC‑7300 meter window now shows the recovery stage and countdown. If the link drops during transmission, check the radio’s TX/RX light immediately and stop TX manually if needed.

- **At the radio.** With the amplifier disabled, personally check that the TX/RX light is green. Click **«Передачу снял вручную — восстановить связь»** and confirm. AutoCQ has 20 seconds to request fresh JTDX status and check whether it can start recovery early.
- **Away from the station.** Never use this button through a remote desktop. The 195-second pause remains in place without receive confirmation. Keep an independent way to stop TX.
- AutoCQ checks returning USB devices, OmniRig and JTDX audio sooner. If it is waiting for the desktop to be idle, leave the keyboard and mouse alone for two seconds.
- Fixed a stall after a second dropout during a new transmission. Each incident permits at most one automatic USB reset and one normal JTDX restart.

Recovery leaves automation off and the alarm latched. Investigate the cause before transmitting again.

Stop automation and close JTDX before updating. Saved USB permission remains in effect. [Recovery guide](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.en.md#usb-recovery-and-jtdx-startup)
