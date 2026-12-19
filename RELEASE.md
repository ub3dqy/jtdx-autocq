# AutoCQ 0.9.68

## Русский

Исправлена защита IC‑7300 при краткой задержке показаний. AutoCQ проверяет мощность и КСВ до запроса дополнительных данных, поэтому задержка показаний напряжения или тока не мешает защите.

- Если IC‑7300 ответил и подтвердил частоту и состояние RX/TX из JTDX, после трёх секунд без показаний AutoCQ даёт приборам ещё до одной секунды. При успешной проверке сеанс продолжается.
- Если трансивер не отвечает, остаётся прежний предел в три секунды. При обнаружении обрыва USB или явной ошибки CAT во время передачи AutoCQ сразу выключает автомат и отправляет команду «Стоп TX».
- Причину остановки видно в журнале и окне «Приборы IC‑7300». При тревоге проверьте TX на самом аппарате. Если связь оборвалась, команда остановки может не дойти.

## English

IC‑7300 protection now checks output and SWR before requesting extra readings. A slow voltage or current reading no longer holds up the protection check.

- After three seconds without readings, AutoCQ retries for up to one more second only if the radio recently confirmed the frequency and RX/TX state shown in JTDX. A successful check keeps the session running.
- Without a radio reply the three-second limit still applies. A detected USB disconnect or explicit CAT error during TX immediately stops automation and sends a Halt TX request.
- The meter window and log show why automation stopped. Check TX on the radio whenever an alarm appears. A broken connection can prevent the stop request from reaching the radio.
