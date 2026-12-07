import { useEffect, useState } from "react";
import { api, errorText, formatDate } from "../api/client";
import DarkSelect from "./DarkSelect";
import { Field } from "./Modal";

const ACTIONS = {
  create: "Поставлено",
  update: "Змінено",
  delete: "Видалено",
};

function formatTime(value) {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "";
  return new Intl.DateTimeFormat("uk-UA", { hour: "2-digit", minute: "2-digit" }).format(date);
}

export default function GradeAuditLog({ subjects }) {
  const [subjectId, setSubjectId] = useState("");
  const [entries, setEntries] = useState([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    setError("");
    api
      .get("/admin/audit", { params: { subjectId: subjectId || undefined, limit: 300 } })
      .then((response) => {
        if (!cancelled) setEntries(response.data);
      })
      .catch((err) => {
        if (!cancelled) setError(errorText(err, "Не вдалося завантажити журнал змін"));
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [subjectId]);

  return (
    <section className="card">
      <div className="mb-4 flex flex-wrap items-end gap-3">
        <div className="mr-auto">
          <h2 className="text-lg font-semibold">Журнал змін оцінок</h2>
          <p className="text-sm text-stone-400">Хто, коли і що змінив у балах. Останні 300 записів.</p>
        </div>
        <Field label="Дисципліна">
          <DarkSelect
            className="w-72"
            value={subjectId}
            onChange={setSubjectId}
            options={[{ value: "", label: "Усі дисципліни" }, ...subjects.map((item) => ({ value: item.id, label: item.title }))]}
          />
        </Field>
      </div>

      {error && <p className="text-sm text-red-300">{error}</p>}
      {loading && <p className="text-sm text-stone-400">Завантаження...</p>}
      {!loading && !error && entries.length === 0 && (
        <p className="text-sm text-stone-400">Змін ще не було. Журнал заповнюється, коли викладач або адміністратор змінює бали.</p>
      )}

      {!loading && entries.length > 0 && (
        <div className="table-wrap">
          <table className="data-table">
            <thead>
              <tr>
                <th>Коли</th>
                <th>Хто</th>
                <th>Дія</th>
                <th>Студент</th>
                <th>Дисципліна</th>
                <th>Тип</th>
                <th>Було</th>
                <th>Стало</th>
              </tr>
            </thead>
            <tbody>
              {entries.map((entry) => (
                <tr key={entry.id}>
                  <td className="whitespace-nowrap">
                    {formatDate(entry.at)} {formatTime(entry.at)}
                  </td>
                  <td>{entry.actorName}</td>
                  <td>{ACTIONS[entry.action] || entry.action}</td>
                  <td>
                    {entry.studentName}
                    {entry.group && <span className="ml-1 text-xs text-stone-500">{entry.group}</span>}
                  </td>
                  <td>{entry.subjectTitle}</td>
                  <td>{entry.gradeType}</td>
                  <td>{entry.oldValue || "—"}</td>
                  <td>{entry.newValue || "—"}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}
