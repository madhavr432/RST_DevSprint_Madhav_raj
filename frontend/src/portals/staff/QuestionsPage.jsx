import { useEffect, useState } from 'react';
import { Plus, Edit2, Trash2 } from 'lucide-react';
import { questionsApi, subjectsApi } from '../../api/client';

function makeDefaultQuestion(subjectId = '') {
  return {
    subjectId,
    questionText: '',
    difficulty: 'Medium',
    marks: 2,
    options: [
      { optionOrder: 1, optionText: '', isCorrect: true },
      { optionOrder: 2, optionText: '', isCorrect: false },
      { optionOrder: 3, optionText: '', isCorrect: false },
      { optionOrder: 4, optionText: '', isCorrect: false },
    ],
  };
}

export function QuestionsPage() {
  const [subjects, setSubjects] = useState([]);
  const [questions, setQuestions] = useState([]);
  const [subjectFilter, setSubjectFilter] = useState('');
  const [difficultyFilter, setDifficultyFilter] = useState('');
  const [error, setError] = useState('');
  const [modalError, setModalError] = useState('');
  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState(null);
  const [form, setForm] = useState(makeDefaultQuestion());
  const [saving, setSaving] = useState(false);

  async function loadAll() {
    try {
      setError('');
      const [subs, qs] = await Promise.all([
        subjectsApi.list(),
        questionsApi.list(subjectFilter, difficultyFilter),
      ]);
      setSubjects(subs);
      setQuestions(qs);
    } catch (err) {
      setError(err.message);
    }
  }

  useEffect(() => {
    loadAll();
  }, [subjectFilter, difficultyFilter]);

  function openCreate() {
    setEditingId(null);
    setModalError('');
    setForm(makeDefaultQuestion(subjects[0]?.id || ''));
    setModalOpen(true);
  }

  function openEdit(q) {
    setEditingId(q.id);
    setModalError('');
    setForm({
      subjectId: q.subjectId,
      questionText: q.questionText,
      difficulty: q.difficulty,
      marks: q.marks,
      options: q.options.map((o) => ({
        optionOrder: o.optionOrder,
        optionText: o.optionText,
        isCorrect: o.isCorrect,
      })),
    });
    setModalOpen(true);
  }

  function setCorrectOption(order) {
    setForm((prev) => ({
      ...prev,
      options: prev.options.map((o) => ({ ...o, isCorrect: o.optionOrder === order })),
    }));
  }

  function setOptionText(order, text) {
    setForm((prev) => ({
      ...prev,
      options: prev.options.map((o) => (o.optionOrder === order ? { ...o, optionText: text } : o)),
    }));
  }

  async function handleSave(e) {
    e.preventDefault();
    if (saving) return;
    setSaving(true);
    setModalError('');
    try {
      const payload = {
        ...form,
        subjectId: Number(form.subjectId),
        marks: Number(form.marks),
      };
      if (editingId) {
        await questionsApi.update(editingId, payload);
      } else {
        await questionsApi.create(payload);
      }
      setModalOpen(false);
      await loadAll();
    } catch (err) {
      setModalError(err.message);
    } finally {
      setSaving(false);
    }
  }

  async function handleDelete(id) {
    if (!window.confirm('Delete this question?')) return;
    setError('');
    try {
      await questionsApi.remove(id);
      await loadAll();
    } catch (err) {
      setError(err.message);
    }
  }

  return (
    <div>
      <div className="page-header">
        <div>
          <h1>MCQ Question Bank</h1>
          <p>Manage 4-option multiple-choice questions with marks and difficulty levels.</p>
        </div>
        <div className="row-actions">
          <select value={subjectFilter} onChange={(e) => setSubjectFilter(e.target.value)}>
            <option value="">All Subjects</option>
            {subjects.map((s) => (
              <option key={s.id} value={s.id}>{s.code} — {s.name}</option>
            ))}
          </select>
          <select value={difficultyFilter} onChange={(e) => setDifficultyFilter(e.target.value)}>
            <option value="">All Difficulties</option>
            <option value="Easy">Easy</option>
            <option value="Medium">Medium</option>
            <option value="Hard">Hard</option>
          </select>
          <button type="button" className="btn btn-primary" onClick={openCreate} disabled={subjects.length === 0}>
            <Plus size={16} /> Add Question
          </button>
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}

      {questions.map((q) => (
        <div className="card" key={q.id}>
          <div style={{ display: 'flex', justifyContent: 'space-between', gap: '1rem', alignItems: 'flex-start' }}>
            <div>
              <div className="row-actions" style={{ marginBottom: '0.45rem' }}>
                <span className="badge badge-info">{q.subjectCode}</span>
                <span
                  className={`badge ${
                    q.difficulty === 'Easy'
                      ? 'badge-success'
                      : q.difficulty === 'Hard'
                      ? 'badge-danger'
                      : 'badge-warning'
                  }`}
                >
                  {q.difficulty}
                </span>
                <span className="badge badge-primary">{q.marks} Marks</span>
              </div>
              <strong style={{ fontSize: '1.02rem' }}>{q.questionText}</strong>
            </div>

            <div className="row-actions">
              <button type="button" className="btn btn-outline btn-sm" onClick={() => openEdit(q)}>
                <Edit2 size={14} /> Edit
              </button>
              <button type="button" className="btn btn-danger btn-sm" onClick={() => handleDelete(q.id)}>
                <Trash2 size={14} /> Delete
              </button>
            </div>
          </div>

          <div className="form-grid" style={{ marginTop: '0.85rem' }}>
            {q.options.map((opt) => (
              <div
                key={opt.id}
                style={{
                  padding: '0.5rem 0.75rem',
                  borderRadius: '8px',
                  border: opt.isCorrect ? '1.5px solid var(--success)' : '1px solid var(--border)',
                  background: opt.isCorrect ? 'var(--success-soft)' : 'var(--surface-alt)',
                }}
              >
                <strong>{opt.optionOrder}.</strong> {opt.optionText}
                {opt.isCorrect && <span style={{ marginLeft: '0.5rem', color: 'var(--success)', fontWeight: 700 }}>✓ Correct</span>}
              </div>
            ))}
          </div>
        </div>
      ))}

      {modalOpen && (
        <div className="modal-backdrop">
          <div className="modal">
            <div className="modal-header">
              <h2>{editingId ? 'Edit Question' : 'Add MCQ Question'}</h2>
              <button type="button" className="btn btn-outline btn-sm" onClick={() => setModalOpen(false)}>
                Close
              </button>
            </div>
            {modalError && <div className="alert alert-error">{modalError}</div>}
            <form onSubmit={handleSave}>
              <div className="form-grid">
                <div className="field">
                  <label>Subject</label>
                  <select
                    required
                    value={form.subjectId}
                    onChange={(e) => setForm({ ...form, subjectId: e.target.value })}
                  >
                    {subjects.map((s) => (
                      <option key={s.id} value={s.id}>{s.name}</option>
                    ))}
                  </select>
                </div>
                <div className="field">
                  <label>Difficulty</label>
                  <select
                    value={form.difficulty}
                    onChange={(e) => setForm({ ...form, difficulty: e.target.value })}
                  >
                    <option value="Easy">Easy</option>
                    <option value="Medium">Medium</option>
                    <option value="Hard">Hard</option>
                  </select>
                </div>
                <div className="field">
                  <label>Marks</label>
                  <input
                    type="number"
                    min={1}
                    max={100}
                    required
                    value={form.marks}
                    onChange={(e) => setForm({ ...form, marks: e.target.value })}
                  />
                </div>
              </div>

              <div className="field">
                <label>Question Text</label>
                <textarea
                  rows={3}
                  required
                  value={form.questionText}
                  onChange={(e) => setForm({ ...form, questionText: e.target.value })}
                />
              </div>

              <div className="field">
                <label>Options (select the 1 correct answer)</label>
                {form.options.map((opt) => (
                  <div
                    key={opt.optionOrder}
                    style={{ display: 'flex', alignItems: 'center', gap: '0.6rem', marginBottom: '0.5rem' }}
                  >
                    <input
                      type="radio"
                      name="correctOption"
                      checked={opt.isCorrect}
                      onChange={() => setCorrectOption(opt.optionOrder)}
                      style={{ width: 'auto' }}
                    />
                    <input
                      required
                      placeholder={`Option ${opt.optionOrder}`}
                      value={opt.optionText}
                      onChange={(e) => setOptionText(opt.optionOrder, e.target.value)}
                    />
                  </div>
                ))}
              </div>

              <div className="row-actions" style={{ justifyContent: 'flex-end' }}>
                <button type="button" className="btn btn-outline" onClick={() => setModalOpen(false)}>
                  Cancel
                </button>
                <button type="submit" className="btn btn-primary" disabled={saving}>
                  {saving ? 'Saving...' : 'Save Question'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
