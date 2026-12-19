# AutoCQ 0.9.61

## Русский

Если зависает сам OmniRig, AutoCQ теперь может переподключить USB IC‑7300 через Windows, даже пока OmniRig не отвечает. Через 12 секунд ожидания AutoCQ останавливает автомат. Перед переподключением он проверяет сохранённое разрешение, трансивер, порт и свежий статус приёма в JTDX.

После недавней передачи в окне IC‑7300 идёт обратный отсчёт. Кнопка **«СТОП»** отменяет ожидающую попытку. Если JTDX не подтвердит приём, сброса не будет. AutoCQ делает одну попытку, проверяет связь и оставляет автомат выключенным. Программы станции остаются открытыми.

Закройте JTDX перед обновлением. Если восстановление уже разрешено для этого IC‑7300 и порта, повторно включать его не нужно. [Как проверить восстановление](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.md#восстановление-usb-и-запуск-jtdx)

## English

AutoCQ can now ask Windows to reconnect the IC‑7300 USB port even when OmniRig itself is frozen. After 12 seconds without a response, AutoCQ stops automation. Before requesting a reset, it checks the saved permission, radio, port and a fresh receive status from JTDX.

The IC‑7300 window shows a countdown after recent transmissions. Click **«СТОП»** to cancel a pending attempt. If JTDX cannot confirm receive mode, AutoCQ skips the reset. AutoCQ makes one attempt, checks the connection and leaves automation stopped. Your station programs stay open.

Close JTDX before updating. Existing USB recovery permission stays valid for the same radio and port. [How to check recovery](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.en.md#usb-recovery-and-jtdx-startup)
