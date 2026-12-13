using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Domain.Calculators;

public sealed record CpmTaskInput(
    Guid TaskId,
    string TaskCode,
    ScheduleTaskLevel TaskLevel,
    Guid? ParentSummaryTaskId,
    int ScheduledDurationDays,
    decimal RawDurationDays,
    decimal RoundingRemainderDays,
    int AssignedOfficials,
    int AssignedHelpers,
    string LaborTrade,
    bool IsManualDateOverride,
    DateOnly ManualStartDate,
    DateOnly ManualEndDate);

public sealed record CpmDependencyInput(
    Guid TaskId,
    Guid PredecessorTaskId,
    ScheduleDependencyType DependencyType,
    int LagDays);

public sealed record CpmScheduledTaskResult(
    Guid TaskId,
    string TaskCode,
    ScheduleTaskLevel TaskLevel,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal RawDurationDays,
    int ScheduledDurationDays,
    decimal RoundingRemainderDays,
    int EarlyStartWorkDay,
    int EarlyFinishWorkDay,
    int LateStartWorkDay,
    int LateFinishWorkDay,
    int TotalFloatDays,
    int FreeFloatDays,
    bool IsCritical);

public sealed record DailyTradeWorkforce(
    string LaborTrade,
    int Officials,
    int Helpers,
    int TotalWorkers);

public sealed record DailyWorkforcePoint(
    DateOnly Date,
    int TotalOfficials,
    int TotalHelpers,
    int TotalWorkers,
    IReadOnlyList<DailyTradeWorkforce> ByTrade);

public sealed record CriticalPathScheduleResult(
    int ProjectDurationWorkDays,
    DateOnly? ProjectStartDate,
    DateOnly? ProjectEndDate,
    decimal TotalRoundingRemainderDays,
    IReadOnlyList<string> CriticalPathTaskCodes,
    IReadOnlyDictionary<Guid, CpmScheduledTaskResult> TasksById,
    IReadOnlyList<DailyWorkforcePoint> DailyWorkforceHistogram);

public static class CriticalPathScheduler
{
    public static CriticalPathScheduleResult Calculate(
        IReadOnlyList<CpmTaskInput> tasks,
        IReadOnlyList<CpmDependencyInput> dependencies,
        WorkCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(tasks);
        ArgumentNullException.ThrowIfNull(dependencies);
        ArgumentNullException.ThrowIfNull(calendar);

        if (tasks.Count == 0)
        {
            return new CriticalPathScheduleResult(
                0,
                null,
                null,
                0.000000m,
                [],
                new Dictionary<Guid, CpmScheduledTaskResult>(),
                []);
        }

        var taskById = tasks.ToDictionary(t => t.TaskId);
        var incoming = tasks.ToDictionary(t => t.TaskId, _ => new List<CpmDependencyInput>());
        var outgoing = tasks.ToDictionary(t => t.TaskId, _ => new List<CpmDependencyInput>());

        foreach (var dep in dependencies)
        {
            if (!taskById.TryGetValue(dep.TaskId, out var succTask))
            {
                throw new ArgumentException($"La tarea dependiente '{dep.TaskId}' no existe en el cronograma.", nameof(dependencies));
            }

            if (!taskById.TryGetValue(dep.PredecessorTaskId, out var predTask))
            {
                throw new ArgumentException(
                    $"La tarea predecesora '{dep.PredecessorTaskId}' de '{succTask.TaskCode}' no existe en el cronograma.",
                    nameof(dependencies));
            }

            if (dep.TaskId == dep.PredecessorTaskId)
            {
                throw new InvalidOperationException(
                    $"Dependencia circular detectada en el cronograma: {predTask.TaskCode} -> {succTask.TaskCode}.");
            }

            incoming[dep.TaskId].Add(dep);
            outgoing[dep.PredecessorTaskId].Add(dep);
        }

        // 1. Kahn's topological sort across all explicit tasks/edges to detect any direct cycle deterministically
        _ = RunTopologicalSortOrThrowCycle(tasks, taskById, incoming, outgoing);

        // Identify summary parents that own child tasks
        var childrenByParent = tasks
            .Where(t => t.ParentSummaryTaskId.HasValue && taskById.ContainsKey(t.ParentSummaryTaskId.Value))
            .GroupBy(t => t.ParentSummaryTaskId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        var summaryParentIds = childrenByParent.Keys.ToHashSet();

        // Compute entry & terminal leaf tasks for every node (handling CHAPTER_SUMMARY WBS dependencies cleanly)
        var entryLeavesByTask = new Dictionary<Guid, List<Guid>>(tasks.Count);
        var terminalLeavesByTask = new Dictionary<Guid, List<Guid>>(tasks.Count);

        foreach (var task in tasks)
        {
            if (!childrenByParent.TryGetValue(task.TaskId, out var children) || children.Count == 0)
            {
                entryLeavesByTask[task.TaskId] = [task.TaskId];
                terminalLeavesByTask[task.TaskId] = [task.TaskId];
                continue;
            }

            var childIdSet = children.Select(c => c.TaskId).ToHashSet();
            var entries = children
                .Where(c => !incoming[c.TaskId].Any(d => childIdSet.Contains(d.PredecessorTaskId)))
                .Select(c => c.TaskId)
                .ToList();
            var terminals = children
                .Where(c => !outgoing[c.TaskId].Any(d => childIdSet.Contains(d.TaskId)))
                .Select(c => c.TaskId)
                .ToList();

            entryLeavesByTask[task.TaskId] = entries.Count > 0 ? entries : children.Select(c => c.TaskId).ToList();
            terminalLeavesByTask[task.TaskId] = terminals.Count > 0 ? terminals : children.Select(c => c.TaskId).ToList();
        }

        // Expand any CHAPTER_SUMMARY dependencies into effective leaf-to-leaf constraints in memory
        var executableTasks = tasks.Where(t => !summaryParentIds.Contains(t.TaskId)).ToList();
        var executableById = executableTasks.ToDictionary(t => t.TaskId);
        var effectiveIncoming = executableTasks.ToDictionary(t => t.TaskId, _ => new List<CpmDependencyInput>());
        var effectiveOutgoing = executableTasks.ToDictionary(t => t.TaskId, _ => new List<CpmDependencyInput>());
        var dedupEdges = new HashSet<(Guid TaskId, Guid PredId, ScheduleDependencyType Type, int Lag)>();

        foreach (var dep in dependencies)
        {
            var predLeaves = dep.DependencyType == ScheduleDependencyType.SS
                ? entryLeavesByTask[dep.PredecessorTaskId]
                : terminalLeavesByTask[dep.PredecessorTaskId];

            var succLeaves = dep.DependencyType == ScheduleDependencyType.FF
                ? terminalLeavesByTask[dep.TaskId]
                : entryLeavesByTask[dep.TaskId];

            foreach (var predLeafId in predLeaves)
            {
                if (!executableById.ContainsKey(predLeafId))
                {
                    continue;
                }

                foreach (var succLeafId in succLeaves)
                {
                    if (!executableById.ContainsKey(succLeafId))
                    {
                        continue;
                    }

                    if (predLeafId == succLeafId)
                    {
                        continue;
                    }

                    var edgeKey = (succLeafId, predLeafId, dep.DependencyType, dep.LagDays);
                    if (!dedupEdges.Add(edgeKey))
                    {
                        continue;
                    }

                    var leafDep = new CpmDependencyInput(succLeafId, predLeafId, dep.DependencyType, dep.LagDays);
                    effectiveIncoming[succLeafId].Add(leafDep);
                    effectiveOutgoing[predLeafId].Add(leafDep);
                }
            }
        }

        // Validate acyclicity on expanded executable leaf DAG as well
        var executableOrder = RunTopologicalSortOrThrowCycle(executableTasks, executableById, effectiveIncoming, effectiveOutgoing);
        var executableSet = executableOrder.ToHashSet();

        var es = new Dictionary<Guid, int>(executableOrder.Count);
        var ef = new Dictionary<Guid, int>(executableOrder.Count);
        var ls = new Dictionary<Guid, int>(executableOrder.Count);
        var lf = new Dictionary<Guid, int>(executableOrder.Count);

        // 2. Forward Pass (FS, SS, FF + LagDays)
        foreach (var taskId in executableOrder)
        {
            var task = taskById[taskId];
            var duration = Math.Max(0, task.ScheduledDurationDays);

            int earlyStart;
            if (task.IsManualDateOverride)
            {
                earlyStart = Math.Max(0, calendar.GetWorkDayIndex(task.ManualStartDate));
            }
            else
            {
                earlyStart = 0;
                foreach (var dep in effectiveIncoming[taskId])
                {
                    if (!executableSet.Contains(dep.PredecessorTaskId))
                    {
                        continue;
                    }

                    var predEs = es[dep.PredecessorTaskId];
                    var predEf = ef[dep.PredecessorTaskId];
                    var candidate = dep.DependencyType switch
                    {
                        ScheduleDependencyType.FS => predEf + dep.LagDays,
                        ScheduleDependencyType.SS => predEs + dep.LagDays,
                        ScheduleDependencyType.FF => predEf + dep.LagDays - duration,
                        _ => predEf + dep.LagDays
                    };

                    if (candidate > earlyStart)
                    {
                        earlyStart = candidate;
                    }
                }
            }

            es[taskId] = Math.Max(0, earlyStart);
            ef[taskId] = es[taskId] + duration;
        }

        var projectEndWorkDay = executableOrder.Count > 0 ? executableOrder.Max(id => ef[id]) : 0;

        // 3. Backward Pass (reverse topological order)
        for (var i = executableOrder.Count - 1; i >= 0; i--)
        {
            var taskId = executableOrder[i];
            var task = taskById[taskId];
            var duration = Math.Max(0, task.ScheduledDurationDays);

            var lateFinish = projectEndWorkDay;
            foreach (var dep in effectiveOutgoing[taskId])
            {
                if (!executableSet.Contains(dep.TaskId))
                {
                    continue;
                }

                var succLs = ls[dep.TaskId];
                var succLf = lf[dep.TaskId];
                var candidateLf = dep.DependencyType switch
                {
                    ScheduleDependencyType.FS => succLs - dep.LagDays,
                    ScheduleDependencyType.SS => (succLs - dep.LagDays) + duration,
                    ScheduleDependencyType.FF => succLf - dep.LagDays,
                    _ => succLs - dep.LagDays
                };

                if (candidateLf < lateFinish)
                {
                    lateFinish = candidateLf;
                }
            }

            lf[taskId] = lateFinish;
            ls[taskId] = lateFinish - duration;
        }

        // 4. Compute floats, criticality, dates, and daily workforce histogram
        var results = new Dictionary<Guid, CpmScheduledTaskResult>(tasks.Count);
        var workforceByDate = new SortedDictionary<DateOnly, Dictionary<string, (int Officials, int Helpers)>>();

        foreach (var taskId in executableOrder)
        {
            var task = taskById[taskId];
            var duration = Math.Max(0, task.ScheduledDurationDays);
            var totalFloat = ls[taskId] - es[taskId];

            var execSuccessors = effectiveOutgoing[taskId].Where(d => executableSet.Contains(d.TaskId)).ToList();
            int freeFloat;
            if (execSuccessors.Count == 0)
            {
                freeFloat = projectEndWorkDay - ef[taskId];
            }
            else
            {
                var minSlack = int.MaxValue;
                foreach (var dep in execSuccessors)
                {
                    var slack = dep.DependencyType switch
                    {
                        ScheduleDependencyType.FS => es[dep.TaskId] - dep.LagDays - ef[taskId],
                        ScheduleDependencyType.SS => es[dep.TaskId] - dep.LagDays - es[taskId],
                        ScheduleDependencyType.FF => ef[dep.TaskId] - dep.LagDays - ef[taskId],
                        _ => es[dep.TaskId] - dep.LagDays - ef[taskId]
                    };

                    if (slack < minSlack)
                    {
                        minSlack = slack;
                    }
                }

                freeFloat = minSlack;
            }

            if (totalFloat >= 0)
            {
                freeFloat = Math.Clamp(freeFloat, 0, totalFloat);
            }

            var isCritical = totalFloat <= 0;

            DateOnly startDate;
            DateOnly endDate;
            if (task.IsManualDateOverride)
            {
                startDate = task.ManualStartDate;
                endDate = task.ManualEndDate;
            }
            else
            {
                (startDate, endDate) = calendar.GetTaskCalendarDates(es[taskId], duration);
            }

            results[taskId] = new CpmScheduledTaskResult(
                task.TaskId,
                task.TaskCode,
                task.TaskLevel,
                startDate,
                endDate,
                MoneyRounding.RoundRate(task.RawDurationDays),
                duration,
                MoneyRounding.RoundRate(task.RoundingRemainderDays),
                es[taskId],
                ef[taskId],
                ls[taskId],
                lf[taskId],
                totalFloat,
                freeFloat,
                isCritical);

            // Accumulate daily workforce histogram across working days (parallel tasks of same trade sum naturally)
            if (task.AssignedOfficials > 0 || task.AssignedHelpers > 0)
            {
                var workDates = task.IsManualDateOverride
                    ? calendar.EnumerateWorkDatesInRange(startDate, endDate)
                    : calendar.EnumerateWorkDates(es[taskId], duration);

                var trade = string.IsNullOrWhiteSpace(task.LaborTrade)
                    ? LaborTradeCatalog.DefaultCode
                    : task.LaborTrade;

                foreach (var workDate in workDates)
                {
                    if (!workforceByDate.TryGetValue(workDate, out var byTrade))
                    {
                        byTrade = new Dictionary<string, (int Officials, int Helpers)>(StringComparer.Ordinal);
                        workforceByDate[workDate] = byTrade;
                    }

                    var current = byTrade.TryGetValue(trade, out var existing) ? existing : (Officials: 0, Helpers: 0);
                    byTrade[trade] = (current.Officials + task.AssignedOfficials, current.Helpers + task.AssignedHelpers);
                }
            }
        }

        // 5. Roll up CHAPTER_SUMMARY tasks from their children
        foreach (var (parentId, children) in childrenByParent)
        {
            var parentTask = taskById[parentId];
            var childResults = children
                .Where(c => results.ContainsKey(c.TaskId))
                .Select(c => results[c.TaskId])
                .ToList();

            if (childResults.Count == 0)
            {
                var (fallbackStart, fallbackEnd) = calendar.GetTaskCalendarDates(0, 0);
                results[parentId] = new CpmScheduledTaskResult(
                    parentTask.TaskId,
                    parentTask.TaskCode,
                    ScheduleTaskLevel.ChapterSummary,
                    fallbackStart,
                    fallbackEnd,
                    0.000000m,
                    0,
                    0.000000m,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    false);
                continue;
            }

            var minStartDate = childResults.Min(c => c.StartDate);
            var maxEndDate = childResults.Max(c => c.EndDate);
            var minEs = childResults.Min(c => c.EarlyStartWorkDay);
            var maxEf = childResults.Max(c => c.EarlyFinishWorkDay);
            var minLs = childResults.Min(c => c.LateStartWorkDay);
            var maxLf = childResults.Max(c => c.LateFinishWorkDay);
            var sumRaw = MoneyRounding.RoundRate(childResults.Sum(c => c.RawDurationDays));
            var sumRemainder = MoneyRounding.RoundRate(childResults.Sum(c => c.RoundingRemainderDays));
            var minTotalFloat = childResults.Min(c => c.TotalFloatDays);
            var minFreeFloat = childResults.Min(c => c.FreeFloatDays);
            var anyCritical = childResults.Any(c => c.IsCritical);

            results[parentId] = new CpmScheduledTaskResult(
                parentTask.TaskId,
                parentTask.TaskCode,
                ScheduleTaskLevel.ChapterSummary,
                minStartDate,
                maxEndDate,
                sumRaw,
                Math.Max(0, maxEf - minEs),
                sumRemainder,
                minEs,
                maxEf,
                minLs,
                maxLf,
                minTotalFloat,
                minFreeFloat,
                anyCritical);
        }

        var histogram = workforceByDate.Select(kvp =>
        {
            var tradePoints = kvp.Value
                .OrderBy(t => t.Key, StringComparer.Ordinal)
                .Select(t => new DailyTradeWorkforce(
                    t.Key,
                    t.Value.Officials,
                    t.Value.Helpers,
                    t.Value.Officials + t.Value.Helpers))
                .ToList();

            var totalOf = tradePoints.Sum(t => t.Officials);
            var totalAy = tradePoints.Sum(t => t.Helpers);
            return new DailyWorkforcePoint(
                kvp.Key,
                totalOf,
                totalAy,
                totalOf + totalAy,
                tradePoints);
        }).ToList();

        var criticalCodes = executableOrder
            .Where(id => results[id].IsCritical)
            .OrderBy(id => results[id].EarlyStartWorkDay)
            .ThenBy(id => results[id].TaskCode, StringComparer.Ordinal)
            .Select(id => results[id].TaskCode)
            .ToList();

        var totalRoundingRemainder = MoneyRounding.RoundRate(
            executableOrder.Sum(id => results[id].RoundingRemainderDays));

        var projectStart = results.Count > 0 ? results.Values.Min(r => r.StartDate) : (DateOnly?)null;
        var projectEnd = results.Count > 0 ? results.Values.Max(r => r.EndDate) : (DateOnly?)null;

        return new CriticalPathScheduleResult(
            projectEndWorkDay,
            projectStart,
            projectEnd,
            totalRoundingRemainder,
            criticalCodes,
            results,
            histogram);
    }

    private static List<Guid> RunTopologicalSortOrThrowCycle(
        IReadOnlyList<CpmTaskInput> tasks,
        Dictionary<Guid, CpmTaskInput> taskById,
        Dictionary<Guid, List<CpmDependencyInput>> incoming,
        Dictionary<Guid, List<CpmDependencyInput>> outgoing)
    {
        var inDegree = tasks.ToDictionary(t => t.TaskId, t => incoming[t.TaskId].Count);
        var ready = new SortedSet<(string Code, Guid Id)>(
            Comparer<(string Code, Guid Id)>.Create((a, b) =>
            {
                var cmp = StringComparer.Ordinal.Compare(a.Code, b.Code);
                return cmp != 0 ? cmp : a.Id.CompareTo(b.Id);
            }));

        foreach (var task in tasks)
        {
            if (inDegree[task.TaskId] == 0)
            {
                ready.Add((task.TaskCode, task.TaskId));
            }
        }

        var order = new List<Guid>(tasks.Count);
        while (ready.Count > 0)
        {
            var current = ready.Min;
            ready.Remove(current);
            order.Add(current.Id);

            foreach (var dep in outgoing[current.Id])
            {
                inDegree[dep.TaskId]--;
                if (inDegree[dep.TaskId] == 0)
                {
                    var succ = taskById[dep.TaskId];
                    ready.Add((succ.TaskCode, succ.TaskId));
                }
            }
        }

        if (order.Count == tasks.Count)
        {
            return order;
        }

        var cyclePath = ExtractCyclePath(tasks, taskById, outgoing, inDegree);
        throw new InvalidOperationException(
            $"Dependencia circular detectada en el cronograma: {cyclePath}.");
    }

    private static string ExtractCyclePath(
        IReadOnlyList<CpmTaskInput> tasks,
        Dictionary<Guid, CpmTaskInput> taskById,
        Dictionary<Guid, List<CpmDependencyInput>> outgoing,
        Dictionary<Guid, int> remainingInDegree)
    {
        var candidates = tasks
            .Where(t => remainingInDegree[t.TaskId] > 0)
            .OrderBy(t => t.TaskCode, StringComparer.Ordinal)
            .Select(t => t.TaskId)
            .ToList();

        var state = new Dictionary<Guid, int>(); // 0 = unvisited, 1 = visiting, 2 = visited
        var stack = new List<Guid>();

        bool Dfs(Guid node, out List<Guid> cycle)
        {
            state[node] = 1;
            stack.Add(node);

            var orderedSuccessors = outgoing[node]
                .Where(d => remainingInDegree[d.TaskId] > 0)
                .OrderBy(d => taskById[d.TaskId].TaskCode, StringComparer.Ordinal);

            foreach (var dep in orderedSuccessors)
            {
                var next = dep.TaskId;
                var nextState = state.GetValueOrDefault(next, 0);
                if (nextState == 1)
                {
                    var idx = stack.IndexOf(next);
                    cycle = [.. stack.Skip(idx), next];
                    return true;
                }

                if (nextState == 0 && Dfs(next, out cycle))
                {
                    return true;
                }
            }

            stack.RemoveAt(stack.Count - 1);
            state[node] = 2;
            cycle = [];
            return false;
        }

        foreach (var start in candidates)
        {
            if (state.GetValueOrDefault(start, 0) == 0 && Dfs(start, out var cycle))
            {
                return string.Join(" -> ", cycle.Select(id => taskById[id].TaskCode));
            }
        }

        return string.Join(" -> ", candidates.Select(id => taskById[id].TaskCode));
    }
}
