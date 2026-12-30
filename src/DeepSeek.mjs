// OpenPet supplies the local exe path above this module when connecting.
import { spawn } from 'node:child_process';
import { dirname } from 'node:path';

export const name = 'openpet-desktop';
export const inject = ['sessions'];
const token = s => String(s ?? '').replace(/[^a-zA-Z0-9._-]/g, '_').slice(0, 96);
const asks = /^(ask_user|ask_question|ask_user_question|request_user_input|request_user_input_async)$/i;

// Project only event types, tool names and correlation IDs. Never read arguments,
// prompts or command text, or send model responses or tool output to OpenPet.
export function observe(ctx, send) {
  const batches = new Map();
  // Background jobs can outlive both a tool result and the enclosing turn.
  // Keep the registry separate from foreground calls and slash commands.
  const jobs = new Map();
  ctx.on('session/event', (session, event) => {
    const d = event.data || {};
    const owner = session.id || session.header?.id;
    const key = token(owner) || 'dsh';
    if (event.type === 'job/registered' || event.type === 'job/settled') {
      // Forked history may contain another session's jobs. Never forward a
      // job id, label, command, or output to the desktop.
      if (!owner || d.owner !== owner || typeof d.jobId !== 'string' || !d.jobId) return;
      const active = jobs.get(owner);
      if (event.type === 'job/registered') {
        if (active) active.add(d.jobId);
        else {
          jobs.set(owner, new Set([d.jobId]));
          send('background', 'job.' + key);
        }
      } else if (active?.delete(d.jobId) && !active.size) {
        jobs.delete(owner);
        const failed = d.status === 'failed' && d.cause !== 'teardown' && d.cause !== 'kill';
        send(failed ? 'error' : 'idle', 'job.' + key);
      }
      return;
    }
    if (event.type === 'command/run' || event.type === 'command/done') {
      if (!d.commandId) return;
      const command = 'cmd.' + token(d.commandId) + '.' + key;
      if (event.type === 'command/run') send('working', command, 'command');
      else send(d.kind === 'error' ? 'error' : 'command_end', command);
      return;
    }
    let batch = batches.get(key);
    function current() {
      if (!batch) {
        if (batches.size >= 96) batches.delete(batches.keys().next().value);
        batch = { calls: new Map(), approvals: new Map() };
        batches.set(key, batch);
      }
      return batch;
    }
    function resume() {
      const tools = [...batch.calls.values()];
      if (batch.approvals.size || tools.some(tool => asks.test(tool))) {
        send('attention', key);
      } else if (tools.length) {
        batch.lastWork = event.time ?? Date.now();
        send('working', key, tools[tools.length - 1]);
      } else {
        batches.delete(key);
        send('tool_end', key);
      }
    }
    // Refresh on real parallel activity near the desktop's 180 s tool timeout.
    // Never synthesize a heartbeat for a stalled tool.
    function stale() {
      return (event.time ?? Date.now()) - batch.lastWork >= 150000;
    }
    switch (event.type) {
      case 'turn/start':
        batches.delete(key);
        send('thinking', key);
        break;
      case 'step/start':
        if (d.step > 1 && !batch) send('thinking', key);
        break;
      case 'tool/call': {
        const tool = token(d.name);
        if (!tool) break;
        const calls = current().calls;
        const first = !calls.size;
        calls.set(d.callId ?? '', tool);
        if (first || asks.test(tool) || (!batch.approvals.size && stale())) resume();
        break;
      }
      case 'tool/result': {
        if (!batch) break;
        const id = d.message?.source?.callId ?? d.message?.toolCallId ?? d.callId ?? '';
        if (!batch.calls.has(id)) break;
        const wasQuestion = asks.test(batch.calls.get(id));
        batch.calls.delete(id);
        // An approval may have no callId or refer to a nested invocation.
        if (batch.approvals.size) break;
        if ((d.error || d.message?.isError) && !batch.calls.size) {
          batches.delete(key);
          send('error', key);
        } else if (wasQuestion || !batch.calls.size || stale()) resume();
        break;
      }
      case 'approval/asked':
        current().approvals.set(d.id, d.callId);
        send('attention', key);
        break;
      case 'approval/decided': {
        if (!batch || !batch.approvals.has(d.id)) break;
        const id = batch.approvals.get(d.id);
        batch.approvals.delete(d.id);
        if (d.outcome !== 'allowed-once') batch.calls.delete(id);
        if (!batch.calls.size && !batch.approvals.size) {
          batches.delete(key);
          send(d.outcome === 'allowed-once' ? 'grateful' : 'idle', key);
        } else resume();
        break;
      }
      case 'turn/end':
        batches.delete(key);
        if (d.reason?.kind === 'completed') {
          send(jobs.has(owner) || session.header?.origin === 'subagent' ? 'idle' : 'done', key);
        } else {
          send(['aborted', 'forked', 'interrupted'].includes(d.reason?.kind) ? 'idle' : 'error', key);
        }
        break;
    }
  });
}

export function apply(ctx) {
  const queue = [];
  let busy = false;
  function flush() {
    if (busy || !queue.length) return;
    busy = true;
    const args = queue.shift();
    const next = () => { busy = false; flush(); };
    try {
      const child = spawn(exe, args, { cwd: dirname(exe), windowsHide: true, shell: false, stdio: 'ignore', timeout: 2000 });
      child.once('error', () => {});
      child.once('close', next);
    } catch { next(); }
  }
  observe(ctx, (state, key, tool) => {
    const args = ['--event', 'deepseek', state, key];
    if (tool) args.push(tool);
    // Under bursts, coalesce superseded updates before dropping an entire
    // lane. Losing a job's only idle signal could leave the laptop out for hours.
    if (queue.length >= 12) {
      const stale = queue.findIndex((entry, i) =>
        entry[3] === key || queue.some((later, j) => j > i && later[3] === entry[3]));
      if (stale >= 0) queue.splice(stale, 1);
      else if (queue.length >= 96) queue.shift();
    }
    queue.push(args);
    flush();
  });
}
