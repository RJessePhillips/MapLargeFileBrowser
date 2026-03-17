// Vanilla JavaScript SPA for browsing, searching, uploading, and downloading files.
// The URL hash stores the current screen state so the app can be refreshed or shared.
(() => {
    const state = {
        mode: 'browse',
        path: '/',
        query: ''
    };

    // Central API base path for easier versioning changes later.
    const apiBase = '/api/v1/files';

    // Cache DOM references used throughout the app.
    const elements = {
        backButton: document.getElementById('backButton'),
        breadcrumb: document.getElementById('breadcrumb'),
        summary: document.getElementById('summary'),
        searchInput: document.getElementById('searchInput'),
        searchButton: document.getElementById('searchButton'),
        fileInput: document.getElementById('fileInput'),
        uploadButton: document.getElementById('uploadButton'),
        statusMessage: document.getElementById('statusMessage'),
        resultsContainer: document.getElementById('resultsContainer'),
        warningBanner: document.getElementById('warningBanner'),
        errorBanner: document.getElementById('errorBanner'),
        errorBannerText: document.getElementById('errorBannerText'),
        closeErrorButton: document.getElementById('closeErrorButton')
    };

    // Used to preserve file-not-found errors across a single refresh.
    const persistedErrorKey = 'maplarge.persistedError';
    const fileNotFoundRefreshKey = 'maplarge.fileNotFoundRefreshTriggered';

    // Parses the current hash route into app state.
    // Examples:
    //   #/browse?path=/Documents
    //   #/search?path=/Logs&query=error
    function parseHash() {
        const rawHash = window.location.hash || '#/browse?path=/';
        const cleaned = rawHash.startsWith('#') ? rawHash.substring(1) : rawHash;
        const [routePart, queryString] = cleaned.split('?');
        const route = routePart || '/browse';
        const params = new URLSearchParams(queryString || '');

        return {
            mode: route.includes('/search') ? 'search' : 'browse',
            path: normalizePath(params.get('path') || '/'),
            query: params.get('query') || ''
        };
    }

    // Writes app state back to the hash so the view is deep-linkable.
    function setHash(nextState) {
        const params = new URLSearchParams();
        params.set('path', normalizePath(nextState.path));

        if (nextState.mode === 'search' && nextState.query) {
            params.set('query', nextState.query);
        }

        const nextHash = `#/${nextState.mode}?${params.toString()}`;

        if (window.location.hash !== nextHash) {
            window.location.hash = nextHash;
            return;
        }

        // hashchange will not fire if the hash stays the same.
        loadFromHash();
    }

    // Normalizes SPA paths into a consistent "/folder/subfolder" format.
    function normalizePath(path) {
        if (!path || path.trim() === '') {
            return '/';
        }

        let normalized = path.replace(/\\/g, '/').trim();

        if (!normalized.startsWith('/')) {
            normalized = `/${normalized}`;
        }

        return normalized;
    }

    // Loads the current route and renders either browse or search results.
    async function loadFromHash() {
        const hashState = parseHash();

        state.mode = hashState.mode;
        state.path = hashState.path;
        state.query = hashState.query;

        // Keep persisted errors visible until the user closes them.
        clearMessages();
        elements.searchInput.value = state.query;

        // Back is enabled when search mode is active or the current path is below root.
        elements.backButton.disabled = !(state.mode === 'search' || state.path !== '/');

        renderBreadcrumb(state.path, state.mode, state.query);

        if (state.mode === 'search' && state.query) {
            await loadSearch();
            return;
        }

        await loadBrowse();
    }

    // Loads the current folder view.
    async function loadBrowse() {
        try {
            elements.summary.textContent = 'Loading...';
            elements.resultsContainer.innerHTML = '';

            const response = await fetch(`${apiBase}/browse?path=${encodeURIComponent(state.path)}`);
            const data = await handleJsonResponse(response);

            elements.summary.textContent =
                `${data.folderCount} folders • ${data.fileCount} files • ${formatBytes(data.totalFileBytes)}`;

            renderBrowseRows(data);
        } catch (error) {
            handleRequestError(error, 'Failed to browse folder.');
        }
    }

    // Loads search results for the current path and query.
    async function loadSearch() {
        try {
            elements.summary.textContent = 'Searching...';
            elements.resultsContainer.innerHTML = '';

            const response = await fetch(
                `${apiBase}/search?path=${encodeURIComponent(state.path)}&query=${encodeURIComponent(state.query)}`
            );

            const data = await handleJsonResponse(response);

            elements.summary.textContent =
                `${data.folderCount} folders • ${data.fileCount} files • ${formatBytes(data.totalFileBytes)} • ${data.totalMatches} matches in ${data.basePath}`;

            renderSearchRows(data);

            if (data.maxResultsHit) {
                showWarning('Search results were capped to keep the app responsive.');
            }
        } catch (error) {
            handleRequestError(error, 'Failed to search folder.');
        }
    }

    // Uploads the selected file to the current path.
    async function handleUpload() {
        const file = elements.fileInput.files[0];

        if (!file) {
            showError('Choose a file before uploading.');
            return;
        }

        clearMessages();
        elements.statusMessage.textContent = 'Uploading...';

        const formData = new FormData();
        formData.append('file', file);

        try {
            const response = await fetch(`${apiBase}/upload?path=${encodeURIComponent(state.path)}`, {
                method: 'POST',
                body: formData
            });

            const data = await handleJsonResponse(response);

            elements.fileInput.value = '';
            elements.statusMessage.textContent = `Uploaded ${data.fileName}`;

            // Allow a future not-found scenario to trigger a refresh again.
            sessionStorage.removeItem(fileNotFoundRefreshKey);

            if (state.mode === 'search' && state.query) {
                await loadSearch();
            } else {
                await loadBrowse();
            }
        } catch (error) {
            handleRequestError(error, 'Upload failed.');
        }
    }

    // Parses a JSON API response and throws a standard Error for failed requests.
    async function handleJsonResponse(response) {
        let body = null;

        try {
            body = await response.json();
        } catch {
            // Fall back to a generic message if the response body is not valid JSON.
        }

        if (!response.ok) {
            const error = new Error(body?.error || 'The request failed.');
            error.status = response.status;
            throw error;
        }

        return body;
    }

    // Centralized request error handling.
    function handleRequestError(error, fallbackMessage) {
        const message = error?.message || fallbackMessage;

        if (shouldRefreshForFileNotFound(error)) {
            refreshPageWithPersistedError(message);
            return;
        }

        showError(message);
    }

    // Treat 404s and equivalent messages as file-or-folder-not-found errors.
    function isFileNotFoundError(error) {
        const message = error?.message || '';
        return error?.status === 404 || /not found/i.test(message);
    }

    // Refresh only once to avoid infinite reload loops on bad deep links.
    function shouldRefreshForFileNotFound(error) {
        if (!isFileNotFoundError(error)) {
            return false;
        }

        return sessionStorage.getItem(fileNotFoundRefreshKey) !== '1';
    }

    // Persists the error and reloads once so the message stays visible after refresh.
    function refreshPageWithPersistedError(message) {
        persistError(`${message} The page was refreshed.`);
        sessionStorage.setItem(fileNotFoundRefreshKey, '1');
        window.location.reload();
    }

    function persistError(message) {
        sessionStorage.setItem(persistedErrorKey, message);
    }

    // Restores a persisted error message after page load.
    function restorePersistedError() {
        const persistedMessage = sessionStorage.getItem(persistedErrorKey);

        if (!persistedMessage) {
            return;
        }

        elements.errorBannerText.textContent = persistedMessage;
        elements.errorBanner.classList.remove('hidden');
    }

    // Clears both the persisted error and the one-time refresh guard.
    function clearPersistedError() {
        sessionStorage.removeItem(persistedErrorKey);
        sessionStorage.removeItem(fileNotFoundRefreshKey);
    }

    // Renders the browse response into rows.
    function renderBrowseRows(data) {
        const rows = [];

        data.folders.forEach(folder => {
            rows.push(createRow({
                icon: '📁',
                name: folder.name,
                type: 'Folder',
                modified: folder.lastModifiedUtc,
                size: '',
                actionText: 'Open',
                onNameClick: () => navigateToBrowse(folder.relativePath),
                onActionClick: () => navigateToBrowse(folder.relativePath)
            }));
        });

        data.files.forEach(file => {
            rows.push(createRow({
                icon: '📄',
                name: file.name,
                type: 'File',
                modified: file.lastModifiedUtc,
                size: formatBytes(file.sizeInBytes),
                actionText: 'Download',
                onNameClick: () => downloadFile(file.relativePath),
                onActionClick: () => downloadFile(file.relativePath)
            }));
        });

        renderRows(rows, 'This folder is empty.');
    }

    // Renders the search response into rows.
    function renderSearchRows(data) {
        const rows = data.results.map(result => createRow({
            icon: result.isDirectory ? '📁' : '📄',
            name: result.name,
            type: result.isDirectory ? `Folder • ${result.parentRelativePath}` : `File • ${result.parentRelativePath}`,
            modified: result.lastModifiedUtc,
            size: result.isDirectory ? '' : formatBytes(result.sizeInBytes),
            actionText: result.isDirectory ? 'Open' : 'Download',
            onNameClick: () => result.isDirectory ? navigateToBrowse(result.relativePath) : downloadFile(result.relativePath),
            onActionClick: () => result.isDirectory ? navigateToBrowse(result.relativePath) : downloadFile(result.relativePath)
        }));

        renderRows(rows, 'No matches found.');
    }

    // Shared row renderer for both browse and search views.
    function renderRows(rows, emptyText) {
        elements.resultsContainer.innerHTML = '';

        if (rows.length === 0) {
            const empty = document.createElement('div');
            empty.className = 'empty-state';
            empty.textContent = emptyText;
            elements.resultsContainer.appendChild(empty);
            return;
        }

        rows.forEach(row => elements.resultsContainer.appendChild(row));
    }

    // Builds a single result row.
    function createRow(options) {
        const row = document.createElement('div');
        row.className = 'grid-row result-row';

        const nameCell = document.createElement('div');
        nameCell.className = 'name-cell';

        const nameButton = document.createElement('button');
        nameButton.type = 'button';
        nameButton.className = 'link-button';
        nameButton.innerHTML = `<span class="icon">${options.icon}</span><span>${escapeHtml(options.name)}</span>`;
        nameButton.addEventListener('click', options.onNameClick);
        nameCell.appendChild(nameButton);

        const typeCell = document.createElement('div');
        typeCell.className = 'type-cell';
        typeCell.textContent = options.type;

        const modifiedCell = document.createElement('div');
        modifiedCell.textContent = formatDate(options.modified);

        const sizeCell = document.createElement('div');
        sizeCell.className = 'align-right';
        sizeCell.textContent = options.size;

        const actionCell = document.createElement('div');
        actionCell.className = 'align-right';

        const actionButton = document.createElement('button');
        actionButton.type = 'button';
        actionButton.className = 'link-button action-link';
        actionButton.textContent = options.actionText;
        actionButton.addEventListener('click', options.onActionClick);
        actionCell.appendChild(actionButton);

        row.append(nameCell, typeCell, modifiedCell, sizeCell, actionCell);
        return row;
    }

    // Renders breadcrumb buttons for the current path.
    function renderBreadcrumb(path, mode, query) {
        elements.breadcrumb.innerHTML = '';

        const segments = path === '/' ? [] : path.split('/').filter(Boolean);
        const allParts = [{ label: '/', path: '/' }];
        let current = '';

        segments.forEach(segment => {
            current += `/${segment}`;
            allParts.push({ label: segment, path: current });
        });

        allParts.forEach((part, index) => {
            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'link-button breadcrumb-link';
            button.textContent = part.label;

            button.addEventListener('click', () => {
                if (mode === 'search' && query) {
                    navigateToSearch(part.path, query);
                    return;
                }

                navigateToBrowse(part.path);
            });

            elements.breadcrumb.appendChild(button);

            if (index < allParts.length - 1) {
                const divider = document.createElement('span');
                divider.textContent = ' / ';
                elements.breadcrumb.appendChild(divider);
            }
        });
    }

    function navigateToBrowse(path) {
        setHash({ mode: 'browse', path, query: '' });
    }

    function navigateToSearch(path, query) {
        setHash({ mode: 'search', path, query });
    }

    // Downloads a file without navigating away from the SPA.
    async function downloadFile(path) {
        clearMessages();

        try {
            const response = await fetch(`${apiBase}/download?path=${encodeURIComponent(path)}`);

            if (!response.ok) {
                let errorMessage = 'Download failed.';

                try {
                    const errorBody = await response.json();
                    errorMessage = errorBody?.error || errorMessage;
                } catch {
                    // Fall back to a generic message if the response body is not JSON.
                }

                const error = new Error(errorMessage);
                error.status = response.status;
                throw error;
            }

            const blob = await response.blob();

            sessionStorage.removeItem(fileNotFoundRefreshKey);

            // Prefer the filename returned by the server when available.
            const contentDisposition = response.headers.get('Content-Disposition') || '';
            const fileNameMatch =
                contentDisposition.match(/filename\*=UTF-8''([^;]+)/i) ||
                contentDisposition.match(/filename="?([^"]+)"?/i);

            const fileName = fileNameMatch
                ? decodeURIComponent(fileNameMatch[1])
                : path.split('/').filter(Boolean).pop() || 'download';

            const downloadUrl = window.URL.createObjectURL(blob);
            const anchor = document.createElement('a');
            anchor.href = downloadUrl;
            anchor.download = fileName;
            document.body.appendChild(anchor);
            anchor.click();
            anchor.remove();
            window.URL.revokeObjectURL(downloadUrl);
        } catch (error) {
            handleRequestError(error, 'Download failed.');
        }
    }

    // Formats bytes into a compact human-readable string.
    function formatBytes(bytes) {
        if (!bytes || bytes === 0) {
            return '0 B';
        }

        const units = ['B', 'KB', 'MB', 'GB', 'TB'];
        let size = bytes;
        let unitIndex = 0;

        while (size >= 1024 && unitIndex < units.length - 1) {
            size /= 1024;
            unitIndex += 1;
        }

        return `${size.toFixed(size >= 10 || unitIndex === 0 ? 0 : 1)} ${units[unitIndex]}`;
    }

    // Formats a server date using the browser locale.
    function formatDate(value) {
        if (!value) {
            return '';
        }

        return new Date(value).toLocaleString();
    }

    // Escapes text before inserting it into innerHTML.
    function escapeHtml(text) {
        const div = document.createElement('div');
        div.textContent = text;
        return div.innerHTML;
    }

    // Clears transient non-error UI messages.
    function clearMessages() {
        elements.statusMessage.textContent = '';
        elements.warningBanner.textContent = '';
        elements.warningBanner.classList.add('hidden');
    }

    function showWarning(message) {
        elements.warningBanner.textContent = message;
        elements.warningBanner.classList.remove('hidden');
    }

    // Shows and persists the current error message.
    function showError(message) {
        persistError(message);
        elements.errorBannerText.textContent = message;
        elements.errorBanner.classList.remove('hidden');
        elements.statusMessage.textContent = '';
    }

    // Hides the error banner and clears its persisted state.
    function hideError() {
        clearPersistedError();
        elements.errorBannerText.textContent = '';
        elements.errorBanner.classList.add('hidden');
    }

    // In search mode, Back returns to the browse view for the same path.
    // Otherwise it moves up one folder level.
    elements.backButton.addEventListener('click', () => {
        if (state.mode === 'search' && state.query) {
            navigateToBrowse(state.path);
            return;
        }

        if (state.path === '/') {
            return;
        }

        const segments = state.path.split('/').filter(Boolean);
        segments.pop();
        const nextPath = segments.length === 0 ? '/' : `/${segments.join('/')}`;
        navigateToBrowse(nextPath);
    });

    elements.searchButton.addEventListener('click', () => {
        const query = elements.searchInput.value.trim();

        if (!query) {
            navigateToBrowse(state.path);
            return;
        }

        navigateToSearch(state.path, query);
    });

    // Submit search on Enter.
    elements.searchInput.addEventListener('keydown', event => {
        if (event.key === 'Enter') {
            elements.searchButton.click();
        }
    });

    elements.uploadButton.addEventListener('click', handleUpload);
    elements.closeErrorButton.addEventListener('click', hideError);

    // Keep the UI in sync with browser navigation and hash updates.
    window.addEventListener('hashchange', loadFromHash);

    // Restore any persisted error before the first render.
    restorePersistedError();

    // Initial render.
    loadFromHash();
})();