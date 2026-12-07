import { useEffect, useRef, useState } from "react";
import { Send, ShieldCheck } from "lucide-react";
import { api, errorText } from "../api/client";
import { useAuth } from "../context/AuthContext";
import { useToast } from "../context/ToastContext";
import { Field } from "./Modal";

const BOT_USERNAME = import.meta.env.VITE_TELEGRAM_BOT || "eger_vspu_bot";
const POLL_MS = 3000;
const POLL_LIMIT_MS = 2 * 60 * 1000;

export default function TwoFactorSettings() {
  const { user, refresh } = useAuth();
  const { push } = useToast();
  const [enabled, setEnabled] = useState(false);
  const [chatId, setChatId] = useState("");
  const [busy, setBusy] = useState(false);
  const [linkUrl, setLinkUrl] = useState("");
  const [waiting, setWaiting] = useState(false);
  const pollRef = useRef(null);

  useEffect(() => {
    setEnabled(Boolean(user?.is2FAEnabled));
    setChatId(user?.telegramChatId || "");
  }, [user]);

  useEffect(() => () => clearInterval(pollRef.current), []);

  const stopWaiting = () => {
    clearInterval(pollRef.current);
    pollRef.current = null;
    setWaiting(false);
  };

  // Чекаємо, поки бот прив'яже чат: опитуємо /auth/me, доки не з'явиться новий Chat ID.
  const waitForLink = (previous) => {
    clearInterval(pollRef.current);
    setWaiting(true);
    const startedAt = Date.now();
    pollRef.current = setInterval(async () => {
      if (Date.now() - startedAt > POLL_LIMIT_MS) {
        stopWaiting();
        return;
      }
      try {
        const { data } = await api.get("/auth/me");
        if (data.telegramChatId && data.telegramChatId !== previous) {
          stopWaiting();
          await refresh();
          push("Telegram прив'язано. Тепер можна увімкнути двофакторну перевірку.");
        }
      } catch {
        /* наступна спроба через кілька секунд */
      }
    }, POLL_MS);
  };

  const linkTelegram = async () => {
    // Вкладку відкриваємо одразу по кліку, інакше браузер заблокує її як спливаюче вікно.
    const tab = window.open("", "_blank");
    setBusy(true);
    try {
      const { data } = await api.post("/auth/telegram-link");
      setLinkUrl(data.url);
      if (tab) tab.location.href = data.url;
      waitForLink(user?.telegramChatId || "");
    } catch (error) {
      tab?.close();
      push(errorText(error, "Не вдалося створити посилання на бота"), "error");
    } finally {
      setBusy(false);
    }
  };

  const save = async (event) => {
    event.preventDefault();
    setBusy(true);
    try {
      await api.put("/auth/2fa", {
        is2FAEnabled: enabled,
        telegramChatId: chatId.trim() || null,
      });
      await refresh();
      push(enabled ? "Двофакторну перевірку увімкнено" : "Двофакторну перевірку вимкнено");
    } catch (error) {
      push(errorText(error, "Не вдалося зберегти налаштування"), "error");
    } finally {
      setBusy(false);
    }
  };

  return (
    <section className="card">
      <div className="mb-3 flex items-center gap-2 text-eger-gold">
        <ShieldCheck size={18} />
        <h2 className="text-lg font-semibold text-stone-50">Двофакторна перевірка</h2>
      </div>
      <ol className="mb-4 list-decimal space-y-1 pl-5 text-sm text-stone-300">
        <li>
          Натисніть «Прив&apos;язати Telegram»: відкриється бот{" "}
          <a className="text-eger-gold hover:underline" href={`https://t.me/${BOT_USERNAME}`} target="_blank" rel="noreferrer">
            @{BOT_USERNAME}
          </a>
          . Натисніть у ньому Start, і чат прив&apos;яжеться сам.
        </li>
        <li>Увімкніть перевірку і збережіть. Наступний вхід запропонує код у Telegram або на пошту цього облікового запису.</li>
        <li>Без Telegram код можна отримувати на пошту. Ідентифікатор чату для неї не потрібен.</li>
      </ol>

      <div className="mb-4 flex flex-wrap items-center gap-3">
        <button type="button" className="btn-primary" onClick={linkTelegram} disabled={busy}>
          <Send size={16} />
          {user?.telegramChatId ? "Прив'язати Telegram заново" : "Прив'язати Telegram"}
        </button>
        {user?.telegramChatId && !waiting && (
          <span className="text-sm text-eger-mint">Telegram прив&apos;язано</span>
        )}
        {waiting && (
          <span className="text-sm text-stone-400">
            Чекаю на Start у боті...{" "}
            {linkUrl && (
              <a className="text-eger-gold hover:underline" href={linkUrl} target="_blank" rel="noreferrer">
                відкрити ще раз
              </a>
            )}
          </span>
        )}
      </div>

      <form className="grid gap-4 md:grid-cols-[1fr_1fr_auto] md:items-end" onSubmit={save}>
        <Field label="Ідентифікатор чату Telegram (можна вписати вручну)">
          <input
            className="field"
            inputMode="numeric"
            value={chatId}
            onChange={(event) => setChatId(event.target.value.replace(/[^\d]/g, ""))}
            placeholder="Наприклад, 123456789"
          />
        </Field>
        <label className="flex items-center gap-3 rounded-lg border border-eger-line px-3 py-2 text-sm">
          <input type="checkbox" checked={enabled} onChange={(event) => setEnabled(event.target.checked)} />
          Увімкнути двофакторну перевірку
        </label>
        <button type="submit" className="btn-primary" disabled={busy}>
          Зберегти
        </button>
      </form>
    </section>
  );
}
