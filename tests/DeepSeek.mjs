import assert from 'node:assert/strict';
import { observe } from '../src/DeepSeek.mjs';

let listener;
const messages = [];
observe({ on(name, fn) {
  assert.equal(name, 'session/event');
  listener = fn;
}}, (...args) => messages.push(args));
function event(type, data, id = 'a') {
  listener({ header: { id } }, { type, data });
}
function take(...expected) {
  assert.deepEqual(messages.splice(0), expected);
}
function start(callId, name, id) {
  event('tool/call', { callId, name, get arguments() { throw Error('private'); } }, id);
}
function finish(callId, isError = false, id) {
  event('tool/result', { message: { source: { callId }, isError } }, id);
}

event('turn/start');
event('step/start', { step: 1 });
start('x', 'bash');
start('y', 'read');
finish('x');
event('step/start', { step: 2 });
finish('not-a-call');
take(['thinking','a'], ['working','a','bash']);
event('tool/result', { message: { toolCallId: 'y' } });
take(['tool_end','a']);
event('step/start', { step: 3 });
start('z', 'ask_user_question');
take(['thinking','a'], ['attention','a']);
finish('z');
event('turn/end', { reason: { kind: 'completed' } });
finish('z');
take(['tool_end','a'], ['done','a']);

start('p', 'bash');
event('approval/asked', { id: 'perm', callId: 'p' });
event('approval/decided', { id: 'perm', outcome: 'allowed-once' });
finish('p', true);
take(['working','a','bash'], ['attention','a'], ['working','a','bash'], ['error','a']);

start('p', 'bash');
event('approval/asked', { id: 'perm', callId: 'p' });
event('approval/decided', { id: 'perm', outcome: 'rejected' });
finish('p', true);
take(['working','a','bash'], ['attention','a'], ['idle','a']);

start('same', 'mcp__plugin__foo');
start('same', 'apply_patch', 'b');
event('command/run', { commandId: '42', get args() { throw Error('private'); } });
event('command/done', { commandId: '42', kind: 'success' });
finish('same', false, 'b');
event('turn/end', { reason: { kind: 'interrupted' } });
finish('same');
take(['working','a','mcp__plugin__foo'], ['working','b','apply_patch'],
  ['working','cmd.42.a','command'], ['command_end','cmd.42.a'], ['tool_end','b'], ['idle','a']);

// An unrelated tool error must not dismiss a pending nested permission.
start('x', 'pwsh');
event('approval/asked', { id: 'perm' });
finish('x', true);
event('approval/decided', { id: 'perm', outcome: 'allowed-once' });
take(['working','a','pwsh'], ['attention','a'], ['grateful','a']);

const completed = { reason: { kind: 'completed' } };
const owner = { id: 'a' };
const child = { header: { id: 'child', origin: 'subagent', parentSession: 'a' } };
event('turn/start');
listener(child, { type: 'turn/start' });
event('turn/end', { reason: { kind: 'aborted' } });
listener(child, { type: 'turn/end', data: completed });
take(['thinking','a'], ['thinking','child'], ['idle','a'], ['idle','child']);

// A job belongs to its original owner. Copied records, duplicate starts,
// unknown settlements and repeated settlements must not release a live job.
function job(type, jobId, status, id = 'a', cause = 'producer') {
  event(type, { owner: 'a', jobId, status, cause, get label() { throw Error('private'); } }, id);
}
event('turn/start');
start('launch', 'pwsh');
job('job/registered', 'one');
job('job/registered', 'one');
job('job/registered', 'two');
job('job/registered', 'one', undefined, 'fork');
finish('launch');
event('turn/end', completed);
take(['thinking','a'], ['working','a','pwsh'], ['background','job.a'], ['tool_end','a'], ['idle','a']);
job('job/settled', 'one', 'completed');
job('job/settled', 'one', 'completed');
job('job/settled', 'two', 'completed', 'fork');
job('job/settled', 'unknown', 'failed');
event('turn/start');
event('turn/end', completed);
take(['thinking','a'], ['idle','a']);
job('job/settled', 'two', 'completed');
event('turn/start');
event('turn/end', completed);
take(['idle','job.a'], ['thinking','a'], ['done','a']);
for (const [status,cause,outcome] of [['failed','producer','error'], ['killed','kill','idle'], ['failed','teardown','idle']]) {
  job('job/registered', 'three');
  job('job/settled', 'three', status, 'a', cause);
  take(['background','job.a'], [outcome,'job.a']);
}

// A late parallel start renews the laptop without flooding rapid batches.
listener(owner, { type: 'tool/call', time: 0, data: { callId: 'long', name: 'pwsh' } });
listener(owner, { type: 'tool/call', time: 185000, data: { callId: 'new', name: 'read' } });
listener(owner, { type: 'tool/result', time: 185500, data: { callId: 'long' } });
finish('new');
take(['working','a','pwsh'], ['working','a','read'], ['tool_end','a']);
console.log('Harness turns, parallel tools, jobs, subagents, slash commands, permissions, privacy: OK');
