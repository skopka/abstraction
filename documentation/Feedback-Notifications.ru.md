# Feedback и Notifications

Версия `0.3.1` для .NET 10, лицензия Apache 2.0. Установите основные библиотеки командой `dotnet add package Skopka.Abstraction --version 0.3.1`. Инструкция по сборке из исходников ниже использует локальный каталог NuGet.

**Feedback** показывает ход и результат действия. **Notifications** сохраняет события для получателя. Например, после сохранения настроек достаточно короткой плашки. При смене пароля приложение может дополнительно записать в ленту событие безопасности.

## Сборка и запуск

Из корня репозитория запустите команды с SDK из global.json. Пример LocalDemo устанавливает 19 пакетов из локальной сборки. Его сервер слушает только 127.0.0.1. В примере используется вымышленная учётная запись, такой способ входа нельзя переносить в рабочий сервис.

```sh
dotnet restore
dotnet test -c Release
dotnet pack -c Release -p:Version=0.3.1 -o artifacts/nuget
dotnet restore samples/LocalDemo --source artifacts/nuget --source https://api.nuget.org/v3/index.json
dotnet run --no-restore --project samples/LocalDemo -- --check
dotnet run --no-restore --project samples/LocalDemo
```

Для консольного приложения достаточно метапакета Skopka.Abstraction. [Полный пример](../samples/Console/Program.cs) выводит Saved, 1 и 0.

```csharp
using Skopka.Abstraction.Feedback;
using Skopka.Abstraction.Notifications;
using Skopka.Abstraction.OperationResult;

var feedback = new FeedbackRunner();
feedback.Message += item => Console.WriteLine(item.Text);
await feedback.ExecuteAsync("settings",
    ct => Task.FromResult(OperationResultFactory.Success()),
    code => code == "success" ? "Saved" : "Could not save",
    ConcurrencyMode.Deduplicate);

var store = new InMemoryNotificationStore();
var inbox = new NotificationCenter(store);
var item = await inbox.SendAsync("alice", "New reply", "Open the thread",
    new NotificationOptions(Link: "/threads/42", SpaceId: "home", GroupKey: "Support"));
Console.WriteLine((await inbox.ListAsync("alice")).UnreadCount);
await inbox.MarkReadAsync("alice", item.Id);
Console.WriteLine((await inbox.ListAsync("alice")).UnreadCount);
```

## Feedback

| Пакет | Назначение |
|---|---|
| Skopka.Abstraction.Feedback.Core | Выполнение действий, очередь сообщений и обработка OperationResult |
| Skopka.Abstraction.Feedback.Web | Модуль JavaScript и CSS для браузера |
| Skopka.Abstraction.Feedback.Blazor | Компоненты FeedbackHost и FeedbackIndicator |
| Skopka.Abstraction.Feedback.Maui | Нативные ContentView и ActivityIndicator |
| @skopka/feedback-react | Хук для React 18+, отдельный модуль JavaScript и типы для TypeScript |

Создавайте FeedbackRunner для одного окна или пользовательского сеанса Blazor.
Методы `Success`, `Info`, `Warning`, `Error` показывают готовый текст.
`Show(result, localize)` передаёт функции перевода код ошибки. Для незнакомого кода
верните нейтральное сообщение. Исключения и детали ответа провайдера могут содержать
служебную информацию. Для прогресса вызовите `ReportProgress(key, 0.5, "Готово наполовину")`.
Если доля неизвестна, передайте null. Пока действие выполняется, компонент показывает
последнее значение. Очередь объединяет одинаковые соседние сообщения, вмещает
32 ожидающих записи и при переполнении убирает самую старую из них. Ошибка остаётся
до закрытия. Другие сообщения в .NET по умолчанию видны шесть секунд.

`ExecuteAsync` и `RunAsync` принимают функцию подтверждения и токен отмены.
При отказе возникает OperationCanceledException. После показа ошибки исключение
передаётся вызывающему коду. По умолчанию используется одна попытка. Увеличивайте
число попыток только для безопасно повторяемых действий. В режиме Allow действия
выполняются параллельно, Queue последовательно выполняет операции с одинаковым
ключом, Deduplicate возвращает общий результат. В последнем случае токен первого
вызова управляет действием, остальные вызовы могут отменять своё ожидание.

В интерактивном Blazor используйте `<FeedbackHost Runner="@runner" BusyText="Сохраняем…" CloseText="Закрыть" />`
и подключите общий файл изолированных стилей приложения. В MAUI создайте
`new Skopka.Abstraction.Feedback.Maui.FeedbackHost(runner)` в потоке интерфейса
и вызовите Dispose при окончательном удалении страницы.

### Браузер и React

В ASP.NET Core подключите статические ресурсы Razor. Рядом с каждым модулем
находится одноимённый CSS. Пример внешнего скрипта для страницы с блоками
#feedback, #center и формой #settings приведён ниже.

```js
import {createFeedback, guardForm, trackNavigation} from '/_content/Skopka.Abstraction.Feedback.Web/feedback.js';
import {mountNotifications} from '/_content/Skopka.Abstraction.Notifications.Web/notifications.js';
const ui = createFeedback(document.querySelector('#feedback'), {position:'bottom-end'});
const guard = guardForm(document.querySelector('#settings'), {presenter: ui, loading:'Сохраняем…'});
const stop = trackNavigation(ui, 'Загружаем…');
const center = mountNotifications(document.querySelector('#center'), { locale:'ru-RU' });
// При удалении страницы вызовите stop(), guard.dispose(), center.destroy(), ui.dispose().
```

Для ручного управления вызовите `ui.busy(true, "Загрузка", .5)`, затем `ui.busy(false)`.
`ui.run("save", save, {success:"Готово",failure:"Ошибка",retry:true})` объединяет одновременные
вызовы с одним ключом, возвращает отклонённый Promise при ошибке и предлагает ручной повтор.
Проверяйте HTTP-статус внутри save. Защита формы сохраняет встроенную валидацию и поля CSRF.
При собственной отправке через fetch сбрасывайте блокировку методом reset().
Защита от дублирования нужна и на сервере.

Доступны позиции top-start, top-end, bottom-start, bottom-end и inline. Цвета задаются
CSS-переменными с префиксами `--sk-feedback-` и `--sk-notifications-`.
Веб-центр принимает словарь text для надписей и locale для дат. Полный пример на русском
находится в samples/LocalDemo/wwwroot/demo.js. Для сборки React выполните npm ci и npm pack
в каталоге web/feedback. [Пример хука](../web/feedback/README.md) использует React из приложения.

## Лента и доставка

| Пакет | Назначение |
|---|---|
| Skopka.Abstraction.Notifications.Core | Лента в памяти, настройки, очередь и обработчик |
| Skopka.Abstraction.Notifications.EntityFrameworkCore | Хранение событий и заданий через EF Core 10 |
| Skopka.Abstraction.Notifications.AspNetCore | Защищённые HTTP-маршруты, CSRF и фоновый обработчик |
| Skopka.Abstraction.Notifications.SignalR | Сигнал обновления для конкретного пользователя |
| Skopka.Abstraction.Notifications.Web | Колокольчик, счётчик, фильтры, группы и настройки |
| Skopka.Abstraction.Notifications.Webhook | webhook · JSON по HTTPS |
| Skopka.Abstraction.Notifications.Email | email · SMTP через MailKit, по умолчанию STARTTLS |
| Skopka.Abstraction.Notifications.Telegram | telegram · текст через Bot API |
| Skopka.Abstraction.Notifications.Firebase | firebase · FCM HTTP v1 с GoogleCredential |
| Skopka.Abstraction.Notifications.WebPush | webpush · шифрованная доставка браузеру с VAPID |
| Skopka.Abstraction.Notifications.Windows | windows · локальное уведомление через WinRT |

### Подключение в ASP.NET Core

Во фрагменте предполагается, что приложение уже настроило аутентификацию,
авторизацию и строку подключения, а также установило Microsoft.EntityFrameworkCore.Sqlite 10.0.16.

```csharp
using Microsoft.EntityFrameworkCore;
using Skopka.Abstraction.Notifications;
using Skopka.Abstraction.Notifications.AspNetCore;
using Skopka.Abstraction.Notifications.EntityFrameworkCore;
using Skopka.Abstraction.Notifications.SignalR;

builder.Services.AddDbContext<NotificationDbContext>(o => o.UseSqlite(connectionString));
builder.Services.AddScoped<INotificationStore, EfNotificationStore>();
builder.Services.AddSkopkaNotifications();
builder.Services.AddSkopkaNotificationSignalR();
builder.Services.AddSkopkaNotificationDispatcher();
// До Build зарегистрируйте INotificationChannel для каждого подключённого канала.
var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapSkopkaNotifications();
app.MapSkopkaNotificationHub();
```

Для рабочей системы используйте выделенную БД и миграции приложения. В новой пустой
тестовой базе можно вызвать Database.EnsureCreatedAsync. Включите внешние ключи.
Событие и его задания записываются одной транзакцией, отдельной от бизнес-операции
приложения. Для повторной отправки передавайте одинаковый GUID в NotificationOptions.Id.
Пока событие существует, дубликат вернёт исходную запись с первоначальными каналами
и расписанием. При смене содержимого или получателя будет ошибка. Удаление снимает
защиту от повторного использования идентификатора. Отправленное сообщение отозвать нельзя.

### Права и HTTP API

Маршруты по умолчанию начинаются с `/notifications`. Получатель берётся из
ClaimTypes.NameIdentifier. Используйте стабильный уникальный идентификатор во всех
пространствах. SpaceId служит для группировки. Проверяйте права на пространство
при отправке и повторно при открытии ресурса. Ссылки должны начинаться с одного
косого слеша и вести на тот же сайт. Запросить отправку другому пользователю через эти маршруты нельзя.

| Метод и путь | Назначение |
|---|---|
| GET / | Страница с offset, limit от 1 до 100 (обычно 30), unreadOnly, общим числом и счётчиком новых |
| GET /token | Получить cookie и токен CSRF |
| POST /{id}/read | 204 при первом прочтении, 404 для отсутствующего или уже прочитанного события |
| POST /read-all | Отметить все прочитанными и вернуть число изменений |
| DELETE /{id} | Удалить событие и оставшиеся задания |
| GET /preferences | Получить настройки доставки |
| PUT /preferences | Заменить настройки через JSON, 400 при некорректных значениях |

Для изменений нужны cookie и заголовок RequestVerificationToken. Включите HTTPS
и запретите общее кэширование, включая ошибки входа. Передайте подключение
SignalR в mountNotifications и подпишитесь до его старта. При подключении,
переподключении и изменении ленты сервер отправляет notificationsChanged без текста
событий. Это команда заново прочитать данные пользователя. Для нескольких узлов
понадобится общая инфраструктура SignalR. Без неё лента обновляется при открытии
панели и по вызову refresh. Группировка по пространству и GroupKey действует в пределах страницы.

### Расписание, повторы и конфиденциальность

По умолчанию событие видно только в ленте. Задайте имена каналов в
NotificationOptions.Channels. Адрес получателя определяйте по доверенным данным
приложения. Пример задания тихих часов и отложенной отправки приведён ниже.

```csharp
await inbox.SetPreferencesAsync("alice", new NotificationPreferences(
    QuietStart: new TimeOnly(22, 0), QuietEnd: new TimeOnly(8, 0), TimeZoneId: "Europe/Moscow"));
var scheduled = await inbox.SendAsync("alice", "Напоминание", "Проверьте задачи",
    new NotificationOptions(["email"], DeliverAfter: DateTimeOffset.UtcNow.AddMinutes(5)));
var status = await inbox.DeliveriesAsync("alice", scheduled.Id);
```

Лента обновляется сразу. DeliverAfter задаёт время внешней отправки. При каждой
попытке проверяются текущие предпочтения. Отключённые каналы и категории
блокируют даже срочные сообщения. Срочность снимает только ограничение тихих часов.
Фоновый обработчик проверяет очередь каждые десять секунд. Можно вызывать DispatchAsync
вручную. По умолчанию за проход обрабатываются до 50 заданий, на попытку даётся
30 секунд. Всего пять попыток с начальной паузой десять секунд, которая удваивается
до одних суток. Если Retry-After больше, применяется срок провайдера. Отсутствие
канала считается постоянной ошибкой. Статусы можно посмотреть через DeliveriesAsync.

Повторная доставка возможна. После сбоя задание снова доступно через тайм-аут попытки
плюс 60 секунд. Используйте стабильный DeliveryId для защиты от дубликатов, если это
поддерживает получатель. Успех означает принятие транспортом. Хранилище в памяти
теряет содержимое при перезапуске. Настройте сроки хранения, удаление данных
пользователя и защиту резервных копий. Исключите ключи и текст событий из журналов.
Отключите перенаправления в HTTP-клиентах провайдеров. Для webhook и Web Push
ограничьте допустимые адреса назначения и исходящие соединения. Храните секреты
SMTP, VAPID и сервисных аккаунтов отдельно от исходников.
Для Windows используйте net10.0-windows10.0.19041.0 и зарегистрированный ID приложения.
В переносимой сборке канал вернёт ошибку без запуска системного уведомления.

## Миграция и проверки

Код, использующий Data, OperationResult и Serialization, менять не требуется.
Метапакет теперь подключает также два базовых модуля Core. Интерфейсы, EF и
провайдеры подключаются отдельно. Существующие данные автоматически не переносятся.

В web/feedback выполните npm ci и npx playwright install chromium.
Перед dotnet test задайте SKOPKA_BROWSER_TESTS=1 и NODE_PATH на каталог node_modules.
Запустите npm test в web/feedback. После установки из локальной папки выполните
`dotnet publish samples/LocalDemo -c Release -o artifacts/site`, затем
`node samples/LocalDemo/check.cjs`. Скрипт сам запускает и останавливает тестовую
установку. Настоящие ключи провайдеров не требуются.

## Браузер и React через NuGet

Установите `dotnet add package Skopka.Abstraction.Feedback.Web --version 0.3.1`. В каталоге `/_content/Skopka.Abstraction.Feedback.Web/` доступны `feedback.js`, `feedback.css` и модуль React `index.js`. Для обычного JavaScript не нужны ни React, ни npm. Приложение на React предоставляет собственный React 18+ через сборщик или карту импортов. В самом NuGet-пакете каталог `react/` содержит адаптер с типами TypeScript.

Для отдельного фронтенда выполните `npm install https://github.com/skopka/abstraction/releases/download/v0.3.1/skopka-feedback-react-0.3.1.tgz`.

В MAUI свойство `FeedbackIndicator.IsBusy` можно привязать к существующей модели экрана через XAML без создания FeedbackRunner. Веб-форма разрешает ввод после загрузки настроек и сохраняет подтверждение при обновлении ленты.

[Пример WebAssembly](../samples/BrowserWasm/App.razor) подключает Blazor и обе веб-библиотеки без серверной среды исполнения. Запустите `dotnet run --project samples/BrowserWasm` после установки пакетов.
