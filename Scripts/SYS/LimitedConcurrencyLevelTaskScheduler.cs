/// <summary>
/// NKLI     : Nigiri - Concurrent task scheduler
/// Copywrite: Abigail Sara Hocking of Newbury, 2020.
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace NKLI.Nigiri.SYS
{
    // Provides a task scheduler that ensures a maximum concurrency level while
    // running on top of the thread pool.
    public class LimitedConcurrencyLevelTaskScheduler : TaskScheduler
    {
        // Indicates whether the current thread is processing work items.
        [ThreadStatic]
        private static bool _currentThreadIsProcessingItems;

        // The list of tasks to be executed
        private readonly LinkedList<Task> _tasks = new LinkedList<Task>(); // protected by lock(_tasks)
        private readonly LinkedList<Task> _tasksBuffered = new LinkedList<Task>();

        // The maximum concurrency level allowed by this scheduler.
        private readonly int _maxDegreeOfParallelism;

        // Indicates whether the scheduler is currently processing work items.
        private int _delegatesQueuedOrRunning;

        // Reference of Tasks to their relative owner positions
        private readonly ConcurrentDictionary<Task, Vector3> taskPositions = new ConcurrentDictionary<Task, Vector3>();
        private int taskPositionsProcessingCount;
        private int taskPositionsQueuedCount;
        public Vector3 TargetPosition;

        // Creates a new instance with the specified degree of parallelism.
        public LimitedConcurrencyLevelTaskScheduler(int maxDegreeOfParallelism)
        {
            if (maxDegreeOfParallelism < 1) throw new ArgumentOutOfRangeException("maxDegreeOfParallelism");
            _maxDegreeOfParallelism = maxDegreeOfParallelism;
        }


        /// <summary>
        /// Adds a task position to the cache
        /// </summary>
        /// <param name="task"></param>
        /// <param name="position"></param>
        private readonly ConcurrentQueue<KeyValuePair<Task, Vector3>> addTaskPositionQueue = new ConcurrentQueue<KeyValuePair<Task, Vector3>>();
        public void AddTaskPostion(Task task, Vector3 position)
        {
            KeyValuePair<Task, Vector3> entry = new KeyValuePair<Task, Vector3>(task, position);
            addTaskPositionQueue.Enqueue(entry);

            Task.Run(() =>
            {
                if (addTaskPositionQueue.TryDequeue(out KeyValuePair<Task, Vector3> localEntry))
                {
                    // Add
                    lock (taskPositions)
                    {
                        taskPositions.TryAdd(localEntry.Key, localEntry.Value);

                        // Update counters
                        taskPositionsProcessingCount = _tasks.Count;
                        taskPositionsQueuedCount = _tasksBuffered.Count;
                    }
                }
            });

            taskPositions.TryAdd(task, position);
        }


        /// <summary>
        /// Removes a task position from the cache
        /// </summary>
        private readonly ConcurrentQueue<Task> removeTaskPositionQueue = new ConcurrentQueue<Task>();
        public void RemoveTaskPosition(Task task)
        {
            if (taskPositions != null)
            {
                // Queue this to pass into the thread
                removeTaskPositionQueue.Enqueue(task);

                // We perform the removal in a thread, as if there are a lot of tasks this can become expensive
                Task.Run(() =>
                {
                // Dequeue
                if (removeTaskPositionQueue.TryDequeue(out Task localTask))
                    {
                        if (localTask != null)
                        {
                            // Remove
                            lock (taskPositions)
                            {
                                taskPositions.TryRemove(localTask, out _);

                                // Update counters
                                taskPositionsProcessingCount = _tasks.Count;
                                taskPositionsQueuedCount = _tasksBuffered.Count;
                            }
                        }
                    }
                });
            }
        }


        /// <summary>
        /// Sorts threads by distance from target position
        /// </summary>
        /// <param name="position"></param>
        public void SortTasks(Vector3 position)
        {
            lock (_tasks)
            {
                if (_tasks.Count > 0)
                {

                    List<Task> localTasks = new List<Task>(_tasksBuffered);

                    foreach(Task task in _tasks)
                    {
                        localTasks.Add(task);
                    }

                    _tasks.Clear();
                    _tasksBuffered.Clear();

                    // Temporary storage of task distances
                    Dictionary<Task, float> taskDistances = new Dictionary<Task, float>();

                    // Calculate distances
                    lock (taskPositions)
                    {
                        foreach (KeyValuePair<Task, Vector3> row in taskPositions)
                        {
                            taskDistances.Add(row.Key, Vector3.Distance(row.Value, position));
                        }
                    }

                    // Sorts dictionary into queue
                    foreach (KeyValuePair<Task, float> row in taskDistances.OrderBy(key => key.Value))
                    {
                        if (localTasks.Contains(row.Key))
                        {
                            if (_tasks.Count < 25) _tasks.AddLast(row.Key); // Add to tasks
                            else _tasksBuffered.AddLast(row.Key);

                            localTasks.Remove(row.Key); // Remove from list
                        }
                        else
                        {
                            taskPositions.TryRemove(row.Key, out _);
                        }
                    }

                    // Add any unsorted tasks left to the end of the task list
                    foreach (Task task in localTasks)
                    {
                        if (_tasks.Count < 25) _tasks.AddLast(task);
                        else _tasksBuffered.AddLast(task);
                    }

                    // Update counters
                    taskPositionsProcessingCount = _tasks.Count;
                    taskPositionsQueuedCount = _tasksBuffered.Count;
                }
            }
        }


        public void GetTaskCount(out int processing, out int queued)
        {
            processing = taskPositionsProcessingCount;
            queued = taskPositionsQueuedCount;
        }


        // Queues a task to the scheduler.
        protected sealed override void QueueTask(Task task)
        {
            // Add the task to the list of tasks to be processed.  If there aren't enough
            // delegates currently queued or running to process tasks, schedule another.
            lock (_tasks)
            {
                _tasks.AddLast(task);
                if (_delegatesQueuedOrRunning < _maxDegreeOfParallelism)
                {
                    ++_delegatesQueuedOrRunning;
                    NotifyThreadPoolOfPendingWork();
                }
            }
        }

        public void QueueNextTasks()
        {
            if (_tasks.Count != 0 || _tasksBuffered.Count != 0) NotifyThreadPoolOfPendingWork();
        }

        // Inform the ThreadPool that there's work to be executed for this scheduler.
        private void NotifyThreadPoolOfPendingWork()
        {
            ThreadPool.UnsafeQueueUserWorkItem(_ =>
            {
                // Note that the current thread is now processing work items.
                // This is necessary to enable in-lining of tasks into this thread.
                _currentThreadIsProcessingItems = true;
                try
                {
                    //SortTasks(TargetPosition);

                    // Process all available items in the queue.
                    while (true)
                    {
                        Task item;
                        lock (_tasks)
                        {
                            // When there are no more items to be processed,
                            // note that we're done processing, and get out.
                            if (_tasks.Count == 0)
                            {
                                --_delegatesQueuedOrRunning;
                                break;
                            }

                            // Get the next item from the queue
                            item = _tasks.First.Value;
                            _tasks.RemoveFirst();
                        }

                        // Execute the task we pulled out of the queue
                        base.TryExecuteTask(item);
                    }

                    // Update counters
                    taskPositionsProcessingCount = _tasks.Count;
                    taskPositionsQueuedCount = _tasksBuffered.Count;
                }
                catch (Exception ex)
                {
                    ThreadManager.Instance().Enqueue(() => Debug.LogError("<Nigiri> [TaskScheduler] Error occurred executing work queue" + Environment.NewLine + ex));
                }
            // We're done processing items on the current thread
            finally { _currentThreadIsProcessingItems = false; }
            }, null);
        }


        // Attempts to execute the specified task on the current thread.
        protected sealed override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
        {
            // If this thread isn't already processing a task, we don't support in-lining
            if (!_currentThreadIsProcessingItems) return false;

            // If the task was previously queued, remove it from the queue
            if (taskWasPreviouslyQueued)
                // Try to run the task.
                if (TryDequeue(task))
                    return base.TryExecuteTask(task);
                else
                    return false;
            else
                return base.TryExecuteTask(task);
        }


        // Attempt to remove a previously scheduled task from the scheduler.
        protected sealed override bool TryDequeue(Task task)
        {
            lock (_tasks) return _tasks.Remove(task);
        }


        // Gets the maximum concurrency level supported by this scheduler.
        public sealed override int MaximumConcurrencyLevel { get { return _maxDegreeOfParallelism; } }

        // Gets an enumerable of the tasks currently scheduled on this scheduler.
        protected sealed override IEnumerable<Task> GetScheduledTasks()
        {
            bool lockTaken = false;
            try
            {
                Monitor.TryEnter(_tasks, ref lockTaken);
                if (lockTaken) return _tasks;
                else throw new NotSupportedException();
            }
            finally
            {
                if (lockTaken) Monitor.Exit(_tasks);
            }
        }
    }
}