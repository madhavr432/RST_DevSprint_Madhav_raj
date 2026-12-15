import { useEffect, useState } from 'react';
import { Plus, Edit2, Trash2, Info } from 'lucide-react';
import { examinationsApi, questionsApi, subjectsApi } from '../../api/client';
import {
  formatLocalDateTime,
  fromDateTimeLocalInput,
  toDateTimeLocalInput,
} from '../../utils/dateTime';

function makeEmptyInlineQuestion() {
  return {
    localKey: `${Date.now()}-${Math.random()}`,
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

export function ExaminationsPage() {
  const [exams, setExams] = useState([]);
  const [subjects, setSubjects] = useState([]);
  const [questions, setQuestions] = useState([]);
  const [students, setStudents] = useState([]);
  const [error, setError] = useState('');
  const [modalError, setModalError] = useState('');
  const [modalOpen, setModalOpen] = useState(false);
  const [publishInfoOpen, setPublishInfoOpen] = useState(false);
  const [editingId, setEditingId] = useState(null);
  const [form, setForm] = useState(null);
  const [saving, setSaving] = useState(false);

  async function loadAll() {
    try {
      setError('');
      const [ex, sub, qs, st] = await Promise.all([
        examinationsApi.list(),
        subjectsApi.list(),
        questionsApi.list(),
        examinationsApi.students(),
      ]);
      setExams(ex);
      setSubjects(sub);
      setQuestions(qs);
      setStudents(st);
    } catch (err) {
      setError(err.message);
    }
  }

  useEffect(() => {
    loadAll();
  }, []);

  function openCreate() {
    const now = new Date();
    const end = new Date(now.getTime() + 24 * 60 * 60 * 1000);
    setEditingId(null);
    setModalError('');
    setPublishInfoOpen(false);
    setForm({
      title: '',
      description: '',
      instructions: 'Do not switch tabs or exit fullscreen. All browser activity is logged.',
      subjectId: subjects[0]?.id || '',
      passingMarks: 2,
      scheduledStartLocal: toDateTimeLocalInput(now.toISOString()),
      scheduledEndLocal: toDateTimeLocalInput(end.toISOString()),
      durationMinutes: 20,
      isPublished: false,
      resultsPublished: false,
      requireAiProctoring: true,
      questionIds: [],
      newQuestions: [makeEmptyInlineQuestion()],
      studentIds: [],
    });
    setModalOpen(true);
  }

  async function openEdit(id) {
    setError('');
    try {
      const detail = await examinationsApi.get(id);
      setEditingId(id);
      setModalError('');
      setPublishInfoOpen(false);
      setForm({
        title: detail.title,
        description: detail.description || '',
        instructions: detail.instructions || '',
        subjectId: detail.subjectId,
        passingMarks: detail.passingMarks,
        scheduledStartLocal: toDateTimeLocalInput(detail.scheduledStartUtc),
        scheduledEndLocal: toDateTimeLocalInput(detail.scheduledEndUtc),
        durationMinutes: detail.durationMinutes || '',
        isPublished: detail.isPublished,
        resultsPublished: detail.resultsPublished,
        requireAiProctoring: Boolean(detail.requireAiProctoring),
        questionIds: detail.questions.map((q) => q.questionId),
        newQuestions: [],
        studentIds: detail.assignedStudents.map((s) => s.id),
      });
      setModalOpen(true);
    } catch (err) {
      setError(err.message);
    }
  }

  function addInlineQuestion() {
    setForm((prev) => ({
      ...prev,
      newQuestions: [...prev.newQuestions, makeEmptyInlineQuestion()],
    }));
  }

  function removeInlineQuestion(index) {
    setForm((prev) => ({
      ...prev,
      newQuestions: prev.newQuestions.filter((_, i) => i !== index),
    }));
  }

  function updateInlineQuestion(index, patch) {
    setForm((prev) => ({
      ...prev,
      newQuestions: prev.newQuestions.map((q, i) => (i === index ? { ...q, ...patch } : q)),
    }));
  }

  function updateInlineOptionText(qIndex, optionOrder, text) {
    setForm((prev) => ({
      ...prev,
      newQuestions: prev.newQuestions.map((q, i) =>
        i !== qIndex
          ? q
          : {
              ...q,
              options: q.options.map((o) =>
                o.optionOrder === optionOrder ? { ...o, optionText: text } : o
              ),
            }
      ),
    }));
  }

  function setInlineCorrectOption(qIndex, optionOrder) {
    setForm((prev) => ({
      ...prev,
      newQuestions: prev.newQuestions.map((q, i) =>
        i !== qIndex
          ? q
          : {
              ...q,
              options: q.options.map((o) => ({ ...o, isCorrect: o.optionOrder === optionOrder })),
            }
      ),
    }));
  }

  function toggleArrayId(field, id) {
    setForm((prev) => {
      const exists = prev[field].includes(id);
      return {
        ...prev,
        [field]: exists ? prev[field].filter((x) => x !== id) : [...prev[field], id],
      };
    });
  }

  async function handleSave(e) {
    e.preventDefault();
    if (saving) return;
    setSaving(true);
    setModalError('');
    try {
      const payload = {
        title: form.title,
        description: form.description || null,
        instructions: form.instructions || null,
        subjectId: Number(form.subjectId),
        passingMarks: Number(form.passingMarks),
        scheduledStartUtc: fromDateTimeLocalInput(form.scheduledStartLocal),
        scheduledEndUtc: fromDateTimeLocalInput(form.scheduledEndLocal),
        durationMinutes: form.durationMinutes ? Number(form.durationMinutes) : null,
        isPublished: form.isPublished,
        resultsPublished: form.resultsPublished,
        requireAiProctoring: Boolean(form.requireAiProctoring),
        questionIds: form.questionIds,
        newQuestions: form.newQuestions.map((q) => ({
          questionText: q.questionText,
          difficulty: q.difficulty,
          marks: Number(q.marks),
          options: q.options,
        })),
        studentIds: form.studentIds,
      };

      if (editingId) {
        await examinationsApi.update(editingId, payload);
      } else {
        await examinationsApi.create(payload);
      }
      setModalOpen(false);
      await loadAll();
    } catch (err) {
      setModalError(err.message);
    } finally {
      setSaving(false);
    }
  }

  async function togglePublish(exam, field) {
    setError('');
    try {
      const nextPub = field === 'isPublished' ? !exam.isPublished : exam.isPublished;
      const nextRes = field === 'resultsPublished' ? !exam.resultsPublished : exam.resultsPublished;
      await examinationsApi.publish(exam.id, nextPub, nextRes);
      await loadAll();
    } catch (err) {
      setError(err.message);
    }
  }

  async function handleDelete(id) {
    if (!window.confirm('Delete this examination?')) return;
    setError('');
    try {
      await examinationsApi.remove(id);
      await loadAll();
    } catch (err) {
      setError(err.message);
    }
  }

  const selectedBankMarks = form
    ? questions.filter((q) => form.questionIds.includes(q.id)).reduce((sum, q) => sum + q.marks, 0)
    : 0;
  const inlineMarks = form
    ? form.newQuestions.reduce((sum, q) => sum + (Number(q.marks) || 0), 0)
    : 0;
  const selectedMarks = selectedBankMarks + inlineMarks;

  return (
    <div>
      <div className="page-header">
        <div>
          <h1>Examinations &amp; Scheduling</h1>
          <p>Schedule UTC exam windows, attach bank questions, assign students, and publish results.</p>
        </div>
        <button type="button" className="btn btn-primary" onClick={openCreate} disabled={subjects.length === 0}>
          <Plus size={16} /> Create Examination
        </button>
      </div>

      {error && <div className="alert alert-error">{error}</div>}

      <div className="card">
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Title</th>
                <th>Subject</th>
                <th>Window (Local Time)</th>
                <th>Duration / Marks</th>
                <th>Status</th>
                <th>Counts</th>
                <th>Publishing</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {exams.map((ex) => (
                <tr key={ex.id}>
                  <td><strong>{ex.title}</strong></td>
                  <td><span className="badge badge-info">{ex.subjectCode}</span></td>
                  <td className="nowrap" style={{ fontSize: '0.84rem' }}>
                    <div>Start: {formatLocalDateTime(ex.scheduledStartUtc)}</div>
                    <div>End: {formatLocalDateTime(ex.scheduledEndUtc)}</div>
                  </td>
                  <td className="nowrap" style={{ fontSize: '0.86rem' }}>
                    <div>{ex.durationMinutes ? `${ex.durationMinutes} min` : 'Full window'}</div>
                    <div>Pass {ex.passingMarks} / {ex.totalMarks}</div>
                  </td>
                  <td>
                    <span
                      className={`badge ${
                        ex.scheduleStatus === 'Active'
                          ? 'badge-success'
                          : ex.scheduleStatus === 'Upcoming'
                          ? 'badge-info'
                          : ''
                      }`}
                    >
                      {ex.scheduleStatus}
                    </span>
                  </td>
                  <td style={{ fontSize: '0.85rem' }}>
                    <div>{ex.questionCount} Qs • {ex.assignedStudentCount} Students • {ex.attemptCount} Attempts</div>
                    <div style={{ marginTop: '0.2rem' }}>
                      <span className={`badge ${ex.requireAiProctoring ? 'badge-primary' : ''}`}>
                        {ex.requireAiProctoring ? 'Cam & Mic Proctoring' : 'Standard Monitoring'}
                      </span>
                    </div>
                  </td>
                  <td>
                    <div className="row-actions">
                      <button
                        type="button"
                        className={`btn btn-sm ${ex.isPublished ? 'btn-primary' : 'btn-outline'}`}
                        onClick={() => togglePublish(ex, 'isPublished')}
                      >
                        {ex.isPublished ? 'Published' : 'Draft'}
                      </button>
                      <button
                        type="button"
                        className={`btn btn-sm ${ex.resultsPublished ? 'btn-student' : 'btn-outline'}`}
                        onClick={() => togglePublish(ex, 'resultsPublished')}
                      >
                        {ex.resultsPublished ? 'Results Live' : 'Results Hidden'}
                      </button>
                    </div>
                  </td>
                  <td className="row-actions">
                    <button type="button" className="btn btn-outline btn-sm" onClick={() => openEdit(ex.id)}>
                      <Edit2 size={14} /> Edit
                    </button>
                    <button type="button" className="btn btn-danger btn-sm" onClick={() => handleDelete(ex.id)}>
                      <Trash2 size={14} />
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {modalOpen && form && (
        <div className="modal-backdrop">
          <div className="modal modal-wide">
            <div className="modal-header">
              <h2>{editingId ? 'Edit Examination' : 'Create Examination'}</h2>
              <button type="button" className="btn btn-outline btn-sm" onClick={() => setModalOpen(false)}>
                Close
              </button>
            </div>
            {modalError && <div className="alert alert-error">{modalError}</div>}
            <form onSubmit={handleSave}>
              <div className="form-grid">
                <div className="field">
                  <label>Title</label>
                  <input required value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} />
                </div>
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
              </div>

              <div className="field">
                <label>Description</label>
                <input value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} />
              </div>

              <div className="field">
                <label>Instructions</label>
                <textarea
                  rows={2}
                  value={form.instructions}
                  onChange={(e) => setForm({ ...form, instructions: e.target.value })}
                />
              </div>

              <div className="form-grid">
                <div className="field">
                  <label>Scheduled Start (Local Time → stored UTC)</label>
                  <input
                    type="datetime-local"
                    required
                    value={form.scheduledStartLocal}
                    onChange={(e) => setForm({ ...form, scheduledStartLocal: e.target.value })}
                  />
                </div>
                <div className="field">
                  <label>Scheduled End (Local Time → stored UTC)</label>
                  <input
                    type="datetime-local"
                    required
                    value={form.scheduledEndLocal}
                    onChange={(e) => setForm({ ...form, scheduledEndLocal: e.target.value })}
                  />
                </div>
              </div>

              <div className="form-grid">
                <div className="field">
                  <label>Duration (Minutes, optional)</label>
                  <input
                    type="number"
                    min={1}
                    max={600}
                    value={form.durationMinutes}
                    onChange={(e) => setForm({ ...form, durationMinutes: e.target.value })}
                  />
                </div>
                <div className="field">
                  <label>Passing Marks (Selected Total: {selectedMarks})</label>
                  <input
                    type="number"
                    min={0}
                    max={selectedMarks || 1000}
                    required
                    value={form.passingMarks}
                    onChange={(e) => setForm({ ...form, passingMarks: e.target.value })}
                  />
                </div>
              </div>

              <div className="field">
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '0.5rem' }}>
                  <label style={{ margin: 0 }}>
                    Create Questions for This Exam ({form.newQuestions.length} new • Auto-saved to Question Bank)
                  </label>
                  <button type="button" className="btn btn-outline btn-sm" onClick={addInlineQuestion}>
                    <Plus size={14} /> Add Question
                  </button>
                </div>

                {form.newQuestions.map((nq, qIndex) => (
                  <div key={nq.localKey} className="question-builder-card">
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '0.65rem' }}>
                      <span className="badge badge-primary">New Question #{qIndex + 1}</span>
                      <button
                        type="button"
                        className="btn btn-danger btn-sm"
                        onClick={() => removeInlineQuestion(qIndex)}
                      >
                        Remove
                      </button>
                    </div>

                    <div className="field">
                      <label>Question Text</label>
                      <textarea
                        rows={2}
                        required
                        placeholder="Enter MCQ question..."
                        value={nq.questionText}
                        onChange={(e) => updateInlineQuestion(qIndex, { questionText: e.target.value })}
                      />
                    </div>

                    <div className="form-grid">
                      <div className="field">
                        <label>Difficulty</label>
                        <select
                          value={nq.difficulty}
                          onChange={(e) => updateInlineQuestion(qIndex, { difficulty: e.target.value })}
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
                          value={nq.marks}
                          onChange={(e) => updateInlineQuestion(qIndex, { marks: e.target.value })}
                        />
                      </div>
                    </div>

                    <div className="field" style={{ marginBottom: 0 }}>
                      <label>Options (select the 1 correct answer)</label>
                      <div className="options-grid">
                        {nq.options.map((opt) => (
                          <div key={opt.optionOrder} className="option-input-row">
                            <input
                              type="radio"
                              name={`inline-correct-${nq.localKey}`}
                              checked={opt.isCorrect}
                              onChange={() => setInlineCorrectOption(qIndex, opt.optionOrder)}
                              style={{ width: 'auto', flexShrink: 0 }}
                            />
                            <input
                              required
                              placeholder={`Option ${opt.optionOrder}`}
                              value={opt.optionText}
                              onChange={(e) => updateInlineOptionText(qIndex, opt.optionOrder, e.target.value)}
                            />
                          </div>
                        ))}
                      </div>
                    </div>
                  </div>
                ))}
              </div>

              <details style={{ marginBottom: '1rem' }}>
                <summary style={{ cursor: 'pointer', fontWeight: 600, fontSize: '0.88rem' }}>
                  Or Reuse Existing Questions from Question Bank ({form.questionIds.length} selected of {questions.length})
                </summary>
                <div className="checklist-box" style={{ marginTop: '0.5rem' }}>
                  {questions.map((q) => (
                    <label key={q.id} className="checklist-item">
                      <input
                        type="checkbox"
                        checked={form.questionIds.includes(q.id)}
                        onChange={() => toggleArrayId('questionIds', q.id)}
                        style={{ width: 'auto' }}
                      />
                      <span>
                        <strong>[{q.subjectCode} • {q.marks}m]</strong> {q.questionText}
                      </span>
                    </label>
                  ))}
                </div>
              </details>

              <div className="field">
                <label>Assign Students ({form.studentIds.length} selected)</label>
                <div className="checklist-box">
                  {students.map((st) => (
                    <label key={st.id} className="checklist-item">
                      <input
                        type="checkbox"
                        checked={form.studentIds.includes(st.id)}
                        onChange={() => toggleArrayId('studentIds', st.id)}
                        style={{ width: 'auto' }}
                      />
                      <span>{st.fullName} ({st.email})</span>
                    </label>
                  ))}
                </div>
              </div>

              <div style={{ marginBottom: '1rem' }}>
                <div className="row-actions" style={{ alignItems: 'center' }}>
                  <label className="checklist-item">
                    <input
                      type="checkbox"
                      checked={form.isPublished}
                      onChange={(e) => setForm({ ...form, isPublished: e.target.checked })}
                      style={{ width: 'auto' }}
                    />
                    <span>Publish Examination</span>
                  </label>
                  <label className="checklist-item">
                    <input
                      type="checkbox"
                      checked={form.resultsPublished}
                      onChange={(e) => setForm({ ...form, resultsPublished: e.target.checked })}
                      style={{ width: 'auto' }}
                    />
                    <span>Publish Results</span>
                  </label>
                  <label className="checklist-item">
                    <input
                      type="checkbox"
                      checked={Boolean(form.requireAiProctoring)}
                      onChange={(e) => setForm({ ...form, requireAiProctoring: e.target.checked })}
                      style={{ width: 'auto' }}
                    />
                    <span>Enable Camera &amp; Mic Proctoring</span>
                  </label>
                  <button
                    type="button"
                    className="btn btn-outline btn-sm"
                    title="What do these publishing options mean?"
                    aria-label="Publishing options information"
                    onClick={() => setPublishInfoOpen((open) => !open)}
                  >
                    <Info size={14} /> Info
                  </button>
                </div>

                {publishInfoOpen && (
                  <div className="alert alert-info" style={{ marginTop: '0.5rem', marginBottom: 0, display: 'block' }}>
                    <div>
                      <strong>Publish Examination:</strong> When unchecked (<em>Draft</em>), only staff can see the exam.
                      Check this to make the exam visible to assigned students (requires at least 1 question).
                    </div>
                    <div style={{ marginTop: '0.35rem' }}>
                      <strong>Publish Results:</strong> The server always grades submissions immediately for staff review.
                      When unchecked, students cannot see their scores yet; check this to release scores under &ldquo;My Results&rdquo;.
                    </div>
                    <div style={{ marginTop: '0.35rem' }}>
                      <strong>Enable Camera &amp; Mic Proctoring:</strong> Requires students to grant webcam &amp; microphone
                      access before starting and streams frames/audio to the Python AI service to log face, gaze, phone,
                      voice, and JPEG snapshot violations.
                    </div>
                  </div>
                )}
              </div>

              <div className="row-actions" style={{ justifyContent: 'flex-end' }}>
                <button type="button" className="btn btn-outline" onClick={() => setModalOpen(false)}>
                  Cancel
                </button>
                <button type="submit" className="btn btn-primary" disabled={saving}>
                  {saving ? 'Saving...' : 'Save Examination'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
