# AutoCQ 0.9.78

## Русский

- Во всех режимах FT8 и FT4 AutoCQ запоминает частоту сеанса и проверяет её по ответам IC-7300 через OmniRig Rig 1. При первом расхождении AutoCQ выключает автомат и сразу отправляет JTDX «Стоп TX», даже если JTDX показывает прежнюю частоту. Дополнительно проверяются сообщения и журнал JTDX.
- Контроль частоты работает при закрытых приборах, на паузе, при ручном вызове и при отключённых порогах КСВ и Po. Звуковую частоту на водопаде можно менять. Перед сменой диапазона остановите автомат и дождитесь приёма.
- При тревоге видны исходная и новая частоты и разница в герцах. Проверьте приём на трансивере, устраните причину и нажмите «Приборы IC-7300 → Сбросить защиту». Убедитесь, что частота в JTDX совпадает с трансивером. Запустите автомат вручную.
- В runtime.log ищите «Перестройка» для команд AutoCQ, ответов, выбора диапазона в JTDX и доступных команд OmniRig. Изменения показаний записываются отдельно. Источник сторонней команды не всегда известен.

Для обновления остановите автомат и закройте JTDX. LogHX можно оставить открытым. Установите обновление через окно «Обновления», нажмите «1. Подготовить» и запустите JTDX обычным способом.

## English

- In every FT8 and FT4 mode AutoCQ compares the session dial with IC-7300 readings via OmniRig Rig 1. At the first mismatch it stops automation and immediately sends Halt TX to JTDX, even if JTDX still shows the previous frequency. It also checks JTDX status messages and log entries.
- Dial checks continue with the meters closed, during pauses and manual calls, and with SWR and Po limits disabled. You can still change the audio offset on the waterfall. Stop automation and wait for receive before changing bands.
- An alarm shows both frequencies and the difference in hertz. Confirm receive on the radio, resolve the cause and click «Приборы IC-7300 → Сбросить защиту» (Meters → Reset protection). Verify that JTDX and the radio agree before restarting automation manually.
- Search runtime.log for «Перестройка» to find AutoCQ tuning commands and replies, JTDX band selections and commands visible through OmniRig. Observed dial changes are logged separately. External commands cannot always be attributed to an application.

To update, stop automation and close JTDX. LogHX can stay open. Install the release through Updates, click «1. Подготовить» (Prepare) and start JTDX as usual.
