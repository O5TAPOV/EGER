import { useEffect, useState } from "react";
import { Bar, BarChart, CartesianGrid, Cell, LabelList, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { api, errorText } from "../api/client";
import DarkSelect from "./DarkSelect";
import { Field } from "./Modal";

// Порядок і кольори від найкращої літери до найгіршої.
const BAND_COLORS = ["#3dbe7a", "#5fb878", "#8fb46a", "#c9a64f", "#e3b15a", "#d07a3a", "#b8433a"];

export default function SubjectAnalytics({ subjects }) {
  const [subjectId, setSubjectId] = useState("");
  const [group, setGroup] = useState("");
  const [data, setData] = useState(null);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!subjectId && subjects.length > 0) setSubjectId(subjects[0].id);
  }, [subjects, subjectId]);

  useEffect(() => {
    if (!subjectId) return;
    let cancelled = false;
    setError("");
    api
      .get(`/analytics/subject/${subjectId}`, { params: { group: group || undefined } })
      .then((response) => {
        if (!cancelled) setData(response.data);
      })
      .catch((err) => {
        if (!cancelled) {
          setData(null);
          setError(errorText(err, "Не вдалося завантажити аналітику"));
        }
      });
    return () => {
      cancelled = true;
    };
  }, [subjectId, group]);

  const subject = subjects.find((item) => item.id === subjectId);
  const groups = subject?.groups || [];
  const chart = (data?.distribution || []).map((bucket) => ({
    letter: bucket.label.split(" ")[0],
    label: bucket.label,
    count: bucket.count,
  }));
  const withFinal = chart.reduce((sum, item) => sum + item.count, 0);

  if (subjects.length === 0) return null;

  return (
    <section className="card mt-4">
      <div className="mb-4 flex flex-wrap items-end gap-3">
        <h2 className="mr-auto text-lg font-semibold">Розподіл оцінок ECTS</h2>
        <Field label="Дисципліна">
          <DarkSelect
            className="w-72"
            value={subjectId}
            onChange={(next) => {
              setSubjectId(next);
              setGroup("");
            }}
            options={subjects.map((item) => ({ value: item.id, label: item.title }))}
          />
        </Field>
        <Field label="Група">
          <DarkSelect
            className="w-40"
            value={group}
            onChange={setGroup}
            options={[{ value: "", label: "Всі групи" }, ...groups.map((code) => ({ value: code, label: code }))]}
          />
        </Field>
      </div>

      {error && <p className="text-sm text-red-300">{error}</p>}

      {data && (
        <>
          <div className="mb-4 flex flex-wrap gap-6 text-sm text-stone-300">
            <span>Студентів: <b className="text-stone-50">{data.studentCount}</b></span>
            <span>Середній бал: <b className="text-stone-50">{data.averageScore}</b></span>
            <span>Успішність: <b className="text-stone-50">{data.passRate}%</b></span>
            <span>З підсумком: <b className="text-stone-50">{withFinal}</b></span>
          </div>
          {withFinal === 0 ? (
            <p className="text-sm text-stone-400">Підсумкових оцінок ще немає, розподіл з'явиться після екзамену чи заліку.</p>
          ) : (
            <div className="h-64">
              <ResponsiveContainer width="100%" height="100%">
                <BarChart data={chart} margin={{ top: 24, right: 8, left: -16, bottom: 0 }}>
                  <CartesianGrid stroke="#234536" vertical={false} />
                  <XAxis dataKey="letter" stroke="#a8a29e" tickLine={false} />
                  <YAxis allowDecimals={false} stroke="#a8a29e" tickLine={false} />
                  <Tooltip
                    cursor={{ fill: "rgba(61, 190, 122, 0.08)" }}
                    contentStyle={{ background: "#0d1c16", border: "1px solid #234536", borderRadius: 8 }}
                    labelStyle={{ color: "#e3b15a" }}
                    itemStyle={{ color: "#f5f5f4" }}
                    formatter={(value) => [value, "студентів"]}
                    labelFormatter={(_, payload) => payload?.[0]?.payload?.label ?? ""}
                  />
                  <Bar dataKey="count" radius={[4, 4, 0, 0]}>
                    <LabelList
                      dataKey="count"
                      position="top"
                      fill="#f5f5f4"
                      fontWeight={600}
                      formatter={(value) => (value > 0 ? value : "")}
                    />
                    {chart.map((item, index) => (
                      <Cell key={item.letter} fill={BAND_COLORS[index % BAND_COLORS.length]} />
                    ))}
                  </Bar>
                </BarChart>
              </ResponsiveContainer>
            </div>
          )}
        </>
      )}
    </section>
  );
}
