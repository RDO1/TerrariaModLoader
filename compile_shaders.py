#!/usr/bin/env python3
# Compiles every .hlsl file in src/mods/ to an .fxb file next to it, which build.sh then puts
# in the DLL of the mod. Only needed after a change to an .hlsl file.
#
# Each function in it that ends in ": COLOR0" becomes a program for the graphics card
# (a "technique") with the same name.
#
# The compiler is libvkd3d-shader, which comes with Steam's Linux runtime. It
# can't write the effect files the game's engine reads, so this adds that part.
import ctypes as c, glob, os, re, struct

c.CDLL(None).prctl(4, 0, 0, 0, 0)  # no crash notification if the compiler ever crashes
here = os.path.dirname(os.path.abspath(__file__))
steam = os.path.expanduser('~/.local/share/Steam/steamapps/common/SteamLinuxRuntime*')
library = c.CDLL(glob.glob(steam + '/**/x86_64-linux-gnu/libvkd3d-shader.so.1', recursive=True)[0])


class Code(c.Structure):
    _fields_ = [('data', c.c_void_p), ('size', c.c_size_t)]

class Hlsl(c.Structure):
    _fields_ = [('type', c.c_int), ('next', c.c_void_p), ('entry', c.c_char_p), ('unused', Code), ('profile', c.c_char_p)]

class Info(c.Structure):
    _fields_ = [('type', c.c_int), ('next', c.c_void_p), ('source', Code), ('source_type', c.c_int), ('target_type', c.c_int),
                ('options', c.c_void_p), ('option_count', c.c_uint), ('log_level', c.c_int), ('source_name', c.c_char_p)]


def compile_shader(text, function, profile):
    source = c.create_string_buffer(text, len(text))
    hlsl = Hlsl(6, None, function.encode(), Code(None, 0), profile)
    info = Info(0, c.cast(c.pointer(hlsl), c.c_void_p), Code(c.cast(source, c.c_void_p), len(text)), 2, 4, None, 0, 3, function.encode())
    result, messages = Code(), c.c_char_p()
    if library.vkd3d_shader_compile(c.byref(info), c.byref(result), c.byref(messages)) < 0:
        raise SystemExit((messages.value or b'').decode())
    return fix_loops(c.string_at(result.data, result.size))

# Leaving a loop compiles to "if a > b, break, else, end if". The engine turns that into a
# program that crashes the graphics driver, but knows the shorter "break if a > b".
def fix_loops(code):
    old = struct.unpack('<%dI' % (len(code) // 4), code)
    new, i = [old[0]], 1
    while i < len(old):
        kind = old[i] & 0xFFFF
        end = i + 1 + (old[i] >> 16 if kind == 0xFFFE else old[i] >> 24 & 15)
        if kind == 41 and [word & 0xFFFF for word in old[end:end + 3]] == [44, 42, 43]:
            new += [old[i] & ~0xFFFF | 45] + list(old[i + 1:end])
            i = end + 3
        else:
            new += old[i:end]
            i = end
    return numbers(*new)


def numbers(*values):
    return struct.pack('<%dI' % len(values), *values)


# The effect file: a table with names, types and first values, then a list that points into
# it, then the compiled programs: one for the pixels, and one for the corners if the .hlsl
# file has a function for that, with the same name and "Corner".
def make_effect(text):
    table = bytearray(4)

    def add(data):
        place = len(table)
        table.extend(data + bytes(-len(data) % 4))
        return place

    def name(text):
        return add(numbers(len(text) + 1) + text.encode() + b'\0')

    lines = text.decode()
    functions = re.findall(r'^float4 (\w+)\(.*(?:\n .*)*: COLOR0$', lines, re.M)
    samplers = [found for found, slot in sorted(re.findall(r'^sampler (\w+) : register\(s(\d+)\)', lines, re.M), key=lambda s: int(s[1]))]
    values = [(found, int(size or 1)) for size, names in re.findall(r'^float([234]?) ([\w, ]+);', lines, re.M) for found in names.split(', ')]

    parameters = b''
    for value, size in values:
        kind = add(numbers(3, 0 if size == 1 else 1, name(value), 0, 0, size, 1))
        parameters += numbers(kind, add(bytes(4 * size)), 0, 0)
    for sampler in samplers:
        parameters += numbers(add(numbers(10, 4, name(sampler), 0, 0)), add(bytes(4)), 0, 0)

    techniques, programs, count = b'', b'', 0
    for i, function in enumerate(functions):
        shaders = [(0x93, 15, compile_shader(text, function, b'ps_3_0'))]
        if (function + 'Corner').encode() in text:
            shaders.append((0x92, 16, compile_shader(text, function + 'Corner', b'vs_3_0')))
        states = b''
        for state, (slot, kind, code) in enumerate(shaders):
            count += 1
            states += numbers(slot, 0, add(numbers(kind, 4, 0, 0, 0)), add(numbers(count)))
            programs += numbers(i, 0, 0xFFFFFFFF, state, 0, len(code)) + code
        techniques += numbers(name(function), 0, 1) + numbers(name(function), 0, len(shaders)) + states

    return (numbers(0xFEFF0901, len(table)) + table
            + numbers(len(values) + len(samplers), len(functions), 0, 1 + count) + parameters + techniques
            + numbers(0, count) + programs)


for path in sorted(glob.glob(here + '/src/mods/**/*.hlsl', recursive=True)):
    effect = make_effect(open(path, 'rb').read())
    open(path[:-4] + 'fxb', 'wb').write(effect)
    print('%s: %d bytes' % (os.path.relpath(path[:-4] + 'fxb', here), len(effect)))
