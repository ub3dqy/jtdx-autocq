# AutoCQ 0.9.59

## Русский

После работы с RS‑BA1 трансивер мог остаться в USB, а при запуске JTDX частота уходила на 55 Гц вверх. Теперь AutoCQ запоминает частоту и в USB, и в USB‑D. После запуска он проверяет USB‑D, FIL1 и полосу 3,2 кГц, восстанавливает их при необходимости и убирает оставшийся стартовый сдвиг +55 Гц. RF POWER остаётся прежним.

Закройте JTDX перед обновлением. Закройте панель Icom через **File → Exit**. На приёме без Split выберите стандартную частоту FT8 или FT4. Нажмите **«1. Подготовить»**, дождитесь сообщения о запомненной частоте и запустите JTDX через LogHX. Результат появится в окне IC‑7300 и в журнале. [Пошаговая инструкция](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.md#восстановление-usb-и-запуск-jtdx)

## English

After using RS‑BA1, the IC‑7300 could stay in USB and JTDX could leave the dial 55 Hz high. AutoCQ now records the starting frequency in either USB or USB‑D. Once JTDX starts, AutoCQ checks USB‑D, FIL1 and the 3.2 kHz passband, restores them if necessary and clears a remaining +55 Hz startup offset. RF POWER stays as set.

Close JTDX before updating. Exit the Icom panel with **File → Exit**. On receive with Split off, tune to a standard FT8 or FT4 dial frequency. Click **«1. Подготовить»** (Prepare), wait for confirmation of the saved frequency and open JTDX from LogHX. The IC‑7300 window and the log show the result. [Step-by-step guide](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.en.md#usb-recovery-and-jtdx-startup)
