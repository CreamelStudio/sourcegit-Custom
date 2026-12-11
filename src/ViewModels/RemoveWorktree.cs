using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Collections;

namespace SourceGit.ViewModels
{
    public class RemoveWorktree : Popup
    {
        public AvaloniaList<Worktree> Targets { get; }

        public bool Force
        {
            get;
            set;
        } = false;

        public RemoveWorktree(Repository repo, IEnumerable<Worktree> targets)
        {
            _repo = repo;
            Targets = new(targets);
        }

        public override async Task<bool> Sure()
        {
            using var lockWatcher = _repo.LockWatcher();
            ProgressDescription = "Remove worktree ...";

            var log = _repo.CreateLog("Remove worktree");
            Use(log);

            var command = new Commands.Worktree(_repo.FullPath).Use(log);
            var count = Targets.Count;
            try
            {
                while (Targets.Count > 0)
                {
                    var target = Targets[0];
                    if (!await command.RemoveAsync(target.Backend, Force))
                        return false;

                    Targets.RemoveAt(0);
                }
                return true;
            }
            finally
            {
                log.Complete();
                if (Targets.Count < count)
                    _repo.MarkBranchesDirtyManually();
            }
        }

        private readonly Repository _repo = null;
    }
}
