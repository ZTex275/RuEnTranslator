window.ruenTranslator = (function () {
    function fallbackCopy(text) {
        try {
            var area = document.createElement('textarea');
            area.value = text;
            area.setAttribute('readonly', '');
            area.style.position = 'fixed';
            area.style.top = '-1000px';
            area.style.opacity = '0';
            document.body.appendChild(area);
            area.focus();
            area.select();
            var ok = document.execCommand('copy');
            document.body.removeChild(area);
            return ok;
        } catch (e) {
            return false;
        }
    }

    async function copy(text) {
        if (!text) {
            return false;
        }

        try {
            if (navigator.clipboard && window.isSecureContext) {
                await navigator.clipboard.writeText(text);
                return true;
            }
        } catch (e) {
            // Fall through to the legacy copy path.
        }

        return fallbackCopy(text);
    }

    function storageGet(key) {
        try {
            return localStorage.getItem(key);
        } catch (e) {
            return null;
        }
    }

    function storageSet(key, value) {
        try {
            localStorage.setItem(key, value);
            return true;
        } catch (e) {
            return false;
        }
    }

    function speak(text, locale) {
        if (!text) {
            return false;
        }

        if (!('speechSynthesis' in window) || typeof SpeechSynthesisUtterance === 'undefined') {
            throw new Error('Speech synthesis is not available in this browser.');
        }

        window.speechSynthesis.cancel();
        var utterance = new SpeechSynthesisUtterance(text);
        utterance.lang = locale || 'en-US';
        utterance.rate = 0.95;
        window.speechSynthesis.speak(utterance);
        return true;
    }

    return {
        copy: copy,
        storageGet: storageGet,
        storageSet: storageSet,
        speak: speak
    };
})();
