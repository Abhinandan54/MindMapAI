(function () {
    const STORAGE_KEY = 'mindmap_lang';
    const SUPPORTED = ['en', 'hi', 'pa', 'te', 'mr', 'ml'];
    const SPEECH_MAP = {
        en: 'en-IN',
        hi: 'hi-IN',
        pa: 'pa-IN',
        te: 'te-IN',
        mr: 'mr-IN',
        ml: 'ml-IN'
    };

    function getCookie(name) {
        const match = document.cookie.match(new RegExp('(?:^|; )' + name + '=([^;]*)'));
        return match ? decodeURIComponent(match[1]) : null;
    }

    function normalize(code) {
        if (!code) return 'en';
        const c = String(code).trim().toLowerCase();
        return SUPPORTED.includes(c) ? c : 'en';
    }

    function getLang() {
        return normalize(getCookie(STORAGE_KEY) || localStorage.getItem(STORAGE_KEY) || 'en');
    }

    function t(key, fallback = '') {
        const data = window.MINDMAP_I18N;
        const lang = getLang();
        if (data?.ui?.[lang]?.[key]) return data.ui[lang][key];
        if (data?.ui?.en?.[key]) return data.ui.en[key];
        return fallback || key;
    }

    function getSpeechLang(lang = getLang()) {
        return SPEECH_MAP[normalize(lang)] || 'en-IN';
    }

    function getQuestionText(qid, fallback = '') {
        const data = window.MINDMAP_I18N;
        const lang = getLang();
        const q = data?.questions?.[String(qid)];
        if (q?.[lang]) return q[lang];
        if (q?.en) return q.en;
        return fallback;
    }

    function getAnswerLabels(lang = getLang()) {
        const data = window.MINDMAP_I18N;
        const defaults = ['Not at all', 'Several days', 'More than half the days', 'Nearly every day'];
        return [0, 1, 2, 3].map(i => data?.answers?.[String(i)]?.[lang] || defaults[i]);
    }

    function getCategoryField(catKey, field, fallback = '') {
        const data = window.MINDMAP_I18N;
        const lang = getLang();
        return data?.categories?.[catKey]?.[field]?.[lang]
            || data?.categories?.[catKey]?.[field]?.en
            || fallback;
    }

    function applyTranslations(lang = getLang()) {
        const data = window.MINDMAP_I18N;
        if (!data) return;

        document.documentElement.lang = lang;

        // Static UI elements
        document.querySelectorAll('[data-i18n]').forEach(el => {
            const key = el.getAttribute('data-i18n');
            const val = data.ui?.[lang]?.[key] || data.ui?.en?.[key];
            if (val) el.textContent = val;
        });

        // Input / textarea placeholders
        document.querySelectorAll('[data-i18n-placeholder]').forEach(el => {
            const key = el.getAttribute('data-i18n-placeholder');
            const val = data.ui?.[lang]?.[key] || data.ui?.en?.[key];
            if (val) el.setAttribute('placeholder', val);
        });

        // Chat quick prompt message text (stored in data-msg-key)
        document.querySelectorAll('[data-i18n-msg]').forEach(el => {
            const key = el.getAttribute('data-i18n-msg');
            const val = data.ui?.[lang]?.[key] || data.ui?.en?.[key];
            if (val) el.setAttribute('data-msg', val);
        });

        // Phase 1 baseline question texts
        document.querySelectorAll('[data-i18n-qid]').forEach(el => {
            const qid = el.getAttribute('data-i18n-qid');
            const val = getQuestionText(qid);
            if (val) el.textContent = val;
        });

        // Phase 1 category headers & tabs
        document.querySelectorAll('[data-i18n-catkey]').forEach(el => {
            const catKey = el.getAttribute('data-i18n-catkey');
            const field = el.getAttribute('data-i18n-catfield') || 'name';
            const val = getCategoryField(catKey, field);
            if (val) el.textContent = val;
        });

        // Answer option labels (0..3)
        const ansLabels = getAnswerLabels(lang);
        document.querySelectorAll('[data-i18n-ans]').forEach(el => {
            const idx = parseInt(el.getAttribute('data-i18n-ans'), 10);
            if (idx >= 0 && idx <= 3 && ansLabels[idx]) {
                el.textContent = ansLabels[idx];
            }
        });

        // Update TTS button labels that aren't currently speaking
        if (window.MindMapTTS) {
            window.MindMapTTS.refreshLabels();
        }
    }

    function setLang(code) {
        const lang = normalize(code);
        document.cookie = `${STORAGE_KEY}=${encodeURIComponent(lang)}; path=/; max-age=31536000; SameSite=Lax`;
        try { localStorage.setItem(STORAGE_KEY, lang); } catch {}

        if (window.MindMapTTS) {
            window.MindMapTTS.stop();
        }

        const sel = document.getElementById('langSelector');
        if (sel && sel.value !== lang) sel.value = lang;

        applyTranslations(lang);
        window.dispatchEvent(new CustomEvent('mindmap:langchange', { detail: { lang } }));
    }

    window.MindMapI18n = {
        getLang,
        setLang,
        t,
        getSpeechLang,
        getQuestionText,
        getAnswerLabels,
        getCategoryField,
        applyTranslations
    };

    document.addEventListener('DOMContentLoaded', () => {
        const current = getLang();
        document.cookie = `${STORAGE_KEY}=${encodeURIComponent(current)}; path=/; max-age=31536000; SameSite=Lax`;
        const sel = document.getElementById('langSelector');
        if (sel) {
            sel.value = current;
            sel.addEventListener('change', (e) => setLang(e.target.value));
        }
        applyTranslations(current);
    });
})();
