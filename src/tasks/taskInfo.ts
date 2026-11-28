// Name, icon and instructions of every task. Pure data, also exported for the VR version.
import type { TaskType } from '../types';

export const TASK_INFO: Record<TaskType, { title: string; icon: string; hint: string }> = {
  wires: { title: 'Connect Wires', icon: '🔌', hint: 'Tap a wire on the left, then the wire of the same color on the right' },
  machine: { title: 'Fix the Machine', icon: '🛠️', hint: 'Stop the needle in the green zone 3 times' },
  download: { title: 'Download Data', icon: '💾', hint: 'Start the download and stay until it finishes' },
  trash: { title: 'Empty the Trash', icon: '🗑️', hint: 'Hold the lever down until the bin is empty' },
  temperature: { title: 'Check Temperature', icon: '🌡️', hint: 'Set the temperature exactly to the target' },
};
