(() => {
    if (!window.signalR) return;

    const count = document.getElementById('notification-count');
    const list = document.getElementById('notification-list');
    if (!count || !list) return;

    const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/notifications')
        .withAutomaticReconnect()
        .build();

    connection.on('notificationReceived', item => {
        const current = Number.parseInt(count.textContent, 10) || 0;
        count.textContent = String(current + 1);

        const empty = list.querySelector('.text-muted');
        if (empty) empty.closest('li')?.remove();

        const row = document.createElement('li');
        const text = document.createElement('span');
        text.className = 'dropdown-item-text small';
        text.textContent = item.message;
        const time = document.createElement('time');
        time.className = 'text-muted';
        time.dateTime = item.createdAtUtc;
        time.textContent = new Date(item.createdAtUtc).toLocaleString();
        text.append(document.createElement('br'), time);
        row.append(text);
        list.prepend(row);
    });

    connection.start().catch(error => console.error('Notification connection failed.', error));
})();
