# AutoCQ 0.9.56

## Русский

Откройте «Журнал и дипломы → IC-7300 · USB и запуск JTDX». На компьютере у станции можно разрешить одну попытку переподключения USB при потере ответа CAT. В [личном кабинете](https://ub3dqy.com/ru/account/remote/) появилась кнопка «Переподключить USB». После сбоя автомат остаётся выключенным.

Отдельно можно сохранить проверенное положение ползунка Pwr в дБ для следующего запуска через «Подготовить». При старте JTDX программа проверяет, не остался ли сдвиг +55 Гц после проверки OmniRig. Другие отклонения она не исправляет.

Для сброса USB нужны права администратора и предварительное разрешение на станции. Используйте без усилителя. При зависшем TX нужен независимый способ остановки. Команды сброса проверены на имитаторе. Реальный порт при тестировании не отключался. [Инструкция](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.md#восстановление-usb-и-запуск-jtdx)

## English

Open «Журнал и дипломы → IC-7300 · USB и запуск JTDX» to allow one USB recovery attempt if CAT stops responding. The [station panel](https://ub3dqy.com/en/account/remote/) now has a Reconnect USB button. Automation stays stopped.

Save a tested Pwr slider level in dB for the next prepared JTDX start. AutoCQ checks for the exact +55 Hz tuning probe left by OmniRig at startup. Other offsets are left alone.

USB recovery requires Windows administrator privileges and local opt-in. Use without an amplifier and keep an independent way to stop TX. The reset was tested on a simulator. No physical USB port was disconnected. [Guide](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.en.md#usb-recovery-and-jtdx-startup)
