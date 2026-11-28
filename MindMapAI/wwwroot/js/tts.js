(function () {
    const synth = window.speechSynthesis || null;
    let activeButton = null;
    let voices = [];
    let showedVoiceHint = false;

    function loadVoices() {
        if (!synth) return;
        voices = synth.getVoices() || [];
    }

    if (synth) {
        loadVoices();
        if (typeof synth.onvoiceschanged !== 'undefined') {
            synth.onvoiceschanged = loadVoices;
        }
    }

    function cleanForSpeech(text) {
        return (text || '')
            .replace(/[*_`#>]/g, ' ')
            .replace(/\s+/g, ' ')
            .trim();
    }

    function findVoice(bcp47, shortCode) {
        if (!voices.length) loadVoices();
        const lowerFull = bcp47.toLowerCase();
        const lowerShort = shortCode.toLowerCase();

        return voices.find(v => v.lang.toLowerCase() === lowerFull)
            || voices.find(v => v.lang.toLowerCase().startsWith(lowerShort + '-'))
            || voices.find(v => v.lang.toLowerCase() === lowerShort)
            || null;
    }

    function setButtonState(btn, speaking) {
        if (!btn) return;
        const t = window.MindMapI18n ? window.MindMapI18n.t : (_, fb) => fb;
        btn.dataset.speaking = speaking ? '1' : '0';
        btn.classList.toggle('is-speaking', speaking);
        btn.textContent = speaking ? t('tts.stop', '⏹️ Stop') : t('tts.listen', '🔊 Listen');
    }

    function refreshLabels() {
        document.querySelectorAll('.tts-btn').forEach(btn => {
            setButtonState(btn, btn.dataset.speaking === '1');
        });
    }

    function stop() {
        if (synth) {
            try { synth.cancel(); } catch {}
        }
        if (activeButton) {
            setButtonState(activeButton, false);
            activeButton = null;
        }
    }

    function showToast(msg) {
        if (showedVoiceHint) return;
        showedVoiceHint = true;
        const div = document.createElement('div');
        div.className = 'tts-toast';
        div.textContent = msg;
        document.body.appendChild(div);
        setTimeout(() => div.remove(), 4500);
    }

    function speak(rawText, buttonEl) {
        if (!synth) {
            showToast('Text-to-Speech is not supported in this browser.');
            return;
        }

        // Clicking the active button toggles stop
        if (buttonEl && buttonEl.dataset.speaking === '1') {
            stop();
            return;
        }

        const text = cleanForSpeech(rawText);
        if (!text) return;

        stop();

        const shortCode = window.MindMapI18n ? window.MindMapI18n.getLang() : 'en';
        const bcp47 = window.MindMapI18n ? window.MindMapI18n.getSpeechLang(shortCode) : 'en-IN';
        const utterance = new SpeechSynthesisUtterance(text);
        utterance.lang = bcp47;
        utterance.rate = 0.95;

        const voice = findVoice(bcp47, shortCode);
        if (voice) {
            utterance.voice = voice;
        } else if (shortCode !== 'en') {
            showToast('Tip: Use Microsoft Edge or install the OS speech voice for best regional audio.');
        }

        activeButton = buttonEl || null;
        setButtonState(activeButton, true);

        utterance.onend = () => {
            if (activeButton === buttonEl) {
                setButtonState(buttonEl, false);
                activeButton = null;
            }
        };
        utterance.onerror = () => {
            if (activeButton === buttonEl) {
                setButtonState(buttonEl, false);
                activeButton = null;
            }
        };

        synth.speak(utterance);
    }

    window.addEventListener('beforeunload', stop);

    window.MindMapTTS = {
        speak,
        stop,
        refreshLabels
    };
})();
