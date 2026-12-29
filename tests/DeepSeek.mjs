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
console.log('Harness session events, parallel tools, slash commands, permissions, privacy: OK');
