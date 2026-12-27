# AutoCQ 0.9.76

## Русский

- Если вы уже передали RR73 или 73, рапорт корреспондента другой станции больше не отменяет ожидающий повтор в JTDX. AutoCQ дослушает период и применит ваш лимит «Повторов 73 без ответа». Ручной «Стоп Tx» остаётся в силе.
- При выборе следующей станции AutoCQ учитывает оба сообщения одного периода. Если станция прощается с одним оператором и уже даёт рапорт другому, модуль пропустит её до нового CQ или прощания. Правило работает в FT8 и FT4, в том числе в мониторинге и при выборе по приоритетным DXCC.
- Приборы IC-7300 используют один рабочий поток для повторных опросов OmniRig. AutoCQ обновляет список станций из левого окна JTDX, когда открыта соответствующая вкладка. Поиск продолжается на всех вкладках.
- В руководстве описана настройка LDG AT-200ProII и IC-7300 для согласования по команде. Кнопки BYPASS и TUNER работают как прежде.

Для обновления остановите автомат и закройте JTDX. LogHX можно оставить открытым. Установите обновление через окно «Обновления», нажмите «1. Подготовить» и запустите JTDX обычным способом.

## English

- After you send RR73 or 73, a report to someone else no longer cancels your pending retry in JTDX. AutoCQ listens through the reply period and observes your sign-off retry limit. A manual Halt Tx still takes precedence.
- When selecting the next station, AutoCQ checks for two messages from the same sender in one period. If a station signs off with one operator and gives another a report, AutoCQ skips it until a new CQ or sign-off. This applies to FT8 and FT4, including monitoring and DXCC priorities.
- The IC-7300 meters reuse one worker for repeated OmniRig polls. AutoCQ refreshes the JTDX station list when its tab is open. The search keeps running on every tab.
- The guide explains how to set up the LDG AT-200ProII and IC-7300 to tune on request. The BYPASS and TUNER commands are unchanged.

To update, stop automation and close JTDX. LogHX can stay open. Install the release through Updates, click «1. Подготовить» (Prepare) and start JTDX as usual.
