# AutoCQ 0.9.69

## Русский

AutoCQ откладывает вызов, если станция из очереди передала рапорт другому оператору. Позывной остаётся на своём месте с отметкой «Занят другой связью».

- Если вы уже успели передать рапорт, AutoCQ пропустит повтор. Автомат продолжит обычную работу, а в режиме мониторинга вернётся к поиску без CQ.
- Станцию снова можно вызвать, когда она позовёт вас, даст CQ или передаст 73, RR73 либо RRR. Если новых сообщений нет, AutoCQ подождёт около минуты в FT8 или 30 секунд в FT4. Новый рапорт другому оператору продлевает ожидание.
- Порядок одновременных вызовов, срок хранения очереди и повторы завершающих сообщений не изменились. Дополнительная настройка не нужна.

## English

AutoCQ defers a queued caller that sends a report to another operator. The caller keeps its place with the status “Занят другой связью” (Busy with another contact).

- If you have already sent a report, AutoCQ skips the repeat and continues normal operation. Monitoring resumes the search without sending CQ.
- The caller becomes eligible again when it calls you, calls CQ or sends 73, RR73 or RRR. If the caller goes quiet, AutoCQ waits about a minute in FT8 or 30 seconds in FT4. A new report to another operator restarts the wait.
- The order of simultaneous callers, queue expiry and sign-off retries stay the same. No extra setup is needed.
