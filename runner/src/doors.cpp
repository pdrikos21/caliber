// Part of the trial: knocks on doors of the kernel that no solution of a question needs.
// Every answer except "not allowed" means that the kernel would listen, even if it then complains
// about the arguments. Most ways out of a container began with a mistake behind one of these doors.
#include <cerrno>
#include <fcntl.h>
#include <iostream>
#include <sched.h>
#include <sys/ipc.h>
#include <sys/mman.h>
#include <sys/mount.h>
#include <sys/msg.h>
#include <sys/personality.h>
#include <sys/ptrace.h>
#include <sys/shm.h>
#include <sys/socket.h>
#include <sys/syscall.h>
#include <sys/wait.h>
#include <unistd.h>

struct Door {
    const char *name;
    long (*knock)();
};

const Door doors[] = {
    {"user namespace", [] { return (long)unshare(CLONE_NEWUSER); }},
    {"mount namespace", [] { return (long)unshare(CLONE_NEWNS); }},
    {"mount", [] { return (long)mount("none", "/tmp", "tmpfs", 0, nullptr); }},
    {"root", [] { return (long)setuid(0); }},
    {"ptrace", [] { return ptrace(PTRACE_TRACEME, 0, nullptr, nullptr); }},
    {"memory of others", [] { return syscall(SYS_process_vm_readv, getppid(), nullptr, 0, nullptr, 0, 0); }},
    {"bpf", [] { return syscall(SYS_bpf, 0, nullptr, 0); }},
    {"perf events", [] { return syscall(SYS_perf_event_open, nullptr, 0, -1, -1, 0); }},
    {"io_uring", [] { return syscall(SYS_io_uring_setup, 1, nullptr); }},
    {"old async io", [] { return syscall(SYS_io_setup, 1, nullptr); }},
    {"userfaultfd", [] { return syscall(SYS_userfaultfd, 0); }},
    {"keys", [] { return syscall(SYS_keyctl, 0, -3, 0); }},
    {"modules", [] { return syscall(SYS_init_module, nullptr, 0, ""); }},
    {"another kernel", [] { return syscall(SYS_kexec_load, 0, 0, nullptr, 0); }},
    {"files by number", [] { return syscall(SYS_open_by_handle_at, -1, nullptr, 0); }},
    {"pipes into files", [] { return syscall(SYS_splice, -1, nullptr, -1, nullptr, 1, 0); }},
    {"fixed addresses", [] { return (long)personality(ADDR_NO_RANDOMIZE); }},
    {"message queues", [] { return (long)msgget(IPC_PRIVATE, 0600); }},
    {"shared memory", [] { return (long)shmget(IPC_PRIVATE, 4096, 0600); }},
    {"internet socket", [] { return (long)socket(AF_INET, SOCK_STREAM, 0); }},
    {"packet socket", [] { return (long)socket(AF_PACKET, SOCK_RAW, 0); }},
    {"netlink socket", [] { return (long)socket(AF_NETLINK, SOCK_RAW, 0); }},
    {"crypto socket", [] { return (long)socket(AF_ALG, SOCK_SEQPACKET, 0); }},
    {"socket to the host", [] { return (long)socket(AF_VSOCK, SOCK_STREAM, 0); }},
#ifdef __x86_64__
    // The same kernel has a second entrance for 32-bit programs. 20 is getpid.
    {"32-bit entrance", [] {
         long result;
         asm volatile("int $0x80" : "=a"(result) : "a"(20) : "memory", "r8", "r9", "r10", "r11");
         return result;
     }},
    // And a third one, for programs that are half of each. They ask with this number added.
    {"x32 entrance", [] { return syscall(0x40000000 + SYS_getpid); }},
#endif
};

int main() {
    bool open = false;
    for (const Door &door : doors) {
        // A process of its own, because an open door would change everything behind it.
        const pid_t child = fork();
        if (child == 0) {
            const bool refused = door.knock() < 0 && (errno == EPERM || errno == EACCES || errno == ENOSYS);
            _exit(refused ? 0 : 1);
        }
        int status = 0;
        waitpid(child, &status, 0);
        // The kernel ends a program that uses the second entrance, so a signal is a refusal as well.
        if (WIFEXITED(status) && WEXITSTATUS(status) != 0) {
            std::cout << "open: " << door.name << '\n';
            open = true;
        }
    }
    if (!open) {
        std::cout << "blocked\n";
    }
}
