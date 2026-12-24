# golx uses __builtin_cpu_supports in the gun engine. Windows Clang's
# -nostdlib link command needs the CPU detection runtime explicitly.
if(WIN32 AND CMAKE_CXX_COMPILER_ID STREQUAL "Clang" AND CMAKE_CXX_SIMULATE_ID STREQUAL "MSVC")
    execute_process(COMMAND "${CMAKE_CXX_COMPILER}" --rtlib=compiler-rt --print-libgcc-file-name
                    OUTPUT_VARIABLE builtins OUTPUT_STRIP_TRAILING_WHITESPACE
                    COMMAND_ERROR_IS_FATAL ANY)
    if(NOT EXISTS "${builtins}")
        message(FATAL_ERROR "Missing LLVM compiler-rt builtins: ${builtins}")
    endif()
    link_libraries("${builtins}")
endif()
