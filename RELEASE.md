# AutoCQ 0.9.77

## Русский

- В JTDX 2.2.160-32A-rc10 исправлена проверка частоты при повторе RR73 и 73. Если корреспондент передал рапорт другой станции или его не удалось декодировать, AutoCQ дослушает период и применит ваш лимит повторов. Ручной «Стоп Tx» по-прежнему останавливает передачу.
- В число повторов входят только переданные завершающие сообщения. Если JTDX передал рапорт вместо повтора или пропустил передачу, AutoCQ даст корреспонденту время ответить. После двух таких сбоев подряд модуль дослушает ответ и продолжит работу по очереди.
- Если включить автомат посреди своего периода TX, AutoCQ дождётся следующей возможности передать полный вызов. Перед выбором станции он ещё раз проверит входящие вызовы.
- В журнале теперь видно, что именно прислал корреспондент перед вашим 73 — RRR или RR73.

Для обновления остановите автомат и закройте JTDX. LogHX можно оставить открытым. Установите обновление через окно «Обновления», нажмите «1. Подготовить» и запустите JTDX обычным способом.

## English

- Fixed the dial frequency check for RR73 and 73 retries in JTDX 2.2.160-32A-rc10. If the other station sends a report to someone else or its signal goes undecoded, AutoCQ listens through the reply period and observes your retry limit. A manual Halt Tx still stops transmission.
- Only transmitted sign-offs count toward the retry limit. If JTDX sends a report in place of a retry or skips the transmission, AutoCQ allows time for a reply. After two consecutive misses it listens through the last reply window and moves on.
- If you enable automation midway through your transmit period, AutoCQ waits for the next opportunity to send a complete call and checks for incoming calls again.
- The log now distinguishes RRR from RR73 when you answer with 73.

To update, stop automation and close JTDX. LogHX can stay open. Install the release through Updates, click «1. Подготовить» (Prepare) and start JTDX as usual.
