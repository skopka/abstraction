import { createFeedback } from '/_content/Skopka.Abstraction.Feedback.Web/feedback.js';
import { mountNotifications } from '/_content/Skopka.Abstraction.Notifications.Web/notifications.js';
const $ = (id) => document.getElementById(id);
const ui = createFeedback($('feedback'), {
  workingLabel: 'Сохраняем…',
  dismissLabel: 'Закрыть',
  retryLabel: 'Повторить',
  elapsedLabel: (n) => n + ' с',
});
const delay = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
$('save').onclick = () => ui.run('save', () => delay(1500), { success: 'Настройки сохранены' });
$('fail').onclick = () => {
  let first = true;
  ui.run(
    'error',
    async () => {
      await delay(500);
      if (first) {
        first = false;
        throw new Error();
      }
    },
    { failure: 'Нет связи. Повторите попытку.', retry: true, success: 'Настройки сохранены' },
  ).catch(() => {});
};
$('progress').onclick = async () => {
  $('progress').disabled = true;
  try {
    for (let i = 0; i <= 10; i++) {
      ui.busy(true, 'Загрузка · ' + i * 10 + '%', i / 10);
      await delay(240);
    }
    ui.show('Загрузка завершена', 'success');
  } finally {
    ui.busy(false);
    $('progress').disabled = false;
  }
};
mountNotifications($('center'), {
  locale: 'ru-RU',
  text: {
    bell: 'Уведомления',
    empty: 'Событий нет',
    read: 'Прочитано',
    readAll: 'Прочитать все',
    remove: 'Удалить',
    previous: 'Назад',
    next: 'Далее',
    error: 'Ошибка запроса',
    preferences: 'Настройки',
    save: 'Сохранить',
    saved: 'Настройки сохранены',
    disabledChannels: 'Отключённые каналы через запятую',
    mutedCategories: 'Отключённые категории через запятую',
    quietStart: 'Начало тихих часов',
    quietEnd: 'Конец тихих часов',
    timeZone: 'Часовой пояс',
    unreadOnly: 'Только непрочитанные',
    priority: 'Приоритет',
    normal: 'Обычный',
    high: 'Высокий',
    urgent: 'Срочный',
  },
});
